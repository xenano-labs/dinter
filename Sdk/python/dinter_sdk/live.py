# SPDX-License-Identifier: MPL-2.0
"""Resolve v3 references, types, units and operation bounds without executing formulas."""

import re
from decimal import Decimal
from dataclasses import dataclass, replace


def _has_text(value):
    return bool(re.search(r"[^\u0009-\u000D\u0020\u0085\u00A0\u1680\u2000-\u200A\u2028\u2029\u202F\u205F\u3000]", value))


@dataclass(frozen=True)
class _Node:
    kind: str
    unit: str | None = None
    work: int = 1
    height: int = 1
    view: bool = False


def _literal(value):
    return "text" if isinstance(value, str) else "boolean" if isinstance(value, bool) else "number"


def check_live(manifest, blocks, pages, require, input_type, length):
    live = manifest["live"]
    data = manifest.get("data", {})
    fields = {name: {f["id"]: f for f in table["fields"]} for name, table in data.items()}
    rules, tables, bindings = (live.get(key, {}) for key in ("rules", "datasets", "bindings"))
    compiled, active, choices, keys = {}, set(), {}, {}
    cost = nodes = 0

    def charge(work):
        nonlocal cost
        cost += work
        require(cost <= 1_000_000, "Live operation budget exceeded")

    def field(name, column):
        require(column in fields.get(name, {}), f"Unknown field: {column}")
        return fields[name][column]

    def expect(node, kind):
        require(node.kind in ("missing", kind), f"Expected {kind}")

    for name, spec in tables.items():
        require(field(name, spec["key"])["type"] == "text", "Missing text key")
        keys[name] = set()
        for row in data[name]["rows"]:
            key = row.get(spec["key"])
            require(isinstance(key, str) and _has_text(key) and key not in keys[name], "Invalid or duplicate key")
            keys[name].add(key)
    for name, spec in bindings.items():
        if "optionsFrom" not in spec:
            continue
        table = blocks[spec["optionsFrom"]]
        column = next(f["field"] for f in table["filters"] if f["selector"] == name)
        rows = data[table["dataset"]]["rows"]
        charge(len(rows))
        values = {row.get(column) for row in rows}
        require(sum(v is not None and not (isinstance(v, str) and not _has_text(v)) for v in values) <= 2048,
                "Too many selector options")
        choices[name] = field(table["dataset"], column)["type"]

    def rule(name, depth=0):
        if name in compiled:
            return compiled[name]
        require(name in rules and name not in active and depth <= 32, f"Missing, cyclic or too deep rule: {name}")
        active.add(name)
        formula = rules[name]
        node = visit(formula["expr"], depth=depth)
        if "unit" in formula:
            expect(node, "number")
            require(node.unit in (None, formula["unit"]), "Invalid rule unit")
            node = replace(node, unit=formula["unit"])
        require(node.height <= 32, "Rule too deep")
        active.remove(name)
        compiled[name] = node
        return node

    def visit(expr, dataset=None, filtering=False, depth=0):
        nonlocal nodes
        nodes += 1
        require(nodes <= 10000 and depth <= 32, "Expression too large")
        if not isinstance(expr, list):
            require(_literal(expr) != "number" or abs(expr) <= 79228162514264337593543950335, "Invalid decimal")
            return _Node(_literal(expr))
        op = expr[0]
        if op == "rule":
            node = rule(expr[1], depth + 1)
            require(not dataset or not node.view, "Row depends on an aggregate")
            return replace(node, work=1, height=node.height + 1)
        if op == "visited":
            require(expr[1] in pages, "Missing visited page")
            return _Node("boolean")
        if op == "input":
            control = blocks.get(expr[1], {})
            require(control.get("type") in ("input", "selector"), "Missing control")
            if expr[1] in choices:
                return _Node(choices[expr[1]])
            if control["type"] == "input":
                kind = control["inputKind"]
                return _Node("date" if kind == "date" else input_type(kind))
            types = {_literal(o["value"]) for o in control["options"] if o["value"] is not None}
            require(len(types) == 1, "Expected one selector value type")
            return _Node(types.pop())
        if op == "missing":
            return _Node("missing")
        if op == "aggregate":
            _, operation, target, measure = expr
            table = blocks.get(target, {})
            require(not dataset and table.get("type") == "table", "Invalid aggregate target")
            name = table["dataset"]
            f = field(name, measure) if measure != "*" else {}
            require(f.get("type") == "number" if f else operation == "count", "Invalid aggregate measure")
            return _Node("number", None if operation == "count" else f.get("unit"),
                         1 + len(data[name]["rows"]), view=True)
        if op in ("row", "cell"):
            name = dataset if op == "row" else expr[1]
            column = expr[-1]
            f = field(name, column)
            if op == "cell":
                require(expr[2] in keys.get(name, set()), "Unknown row key")
            require((op == "row" and filtering) or column not in tables.get(name, {}).get("columns", {}),
                    "Expected a source column")
            return _Node(f["type"], f.get("unit"))

        args = [visit(arg, dataset, filtering, depth + 1) for arg in expr[1:]]
        work = 1 + sum(arg.work for arg in args)
        height = 1 + max((arg.height for arg in args), default=0)
        require(work <= 1_000_000 and height <= 32, "Expression too large")
        units = [a.unit for a in args[1 if op == "if" else 0:] if a.unit is not None]
        comparison = op in ("eq", "lt", "le", "gt", "ge")
        kind, unit = "number", None
        if comparison or op in ("add", "sub", "min", "max", "if"):
            require(len(set(units)) <= 1, "Incompatible units")
            if not comparison and units:
                unit = units[0]
        if op == "if":
            expect(args[0], "boolean")
            kind = args[2].kind if args[1].kind == "missing" else args[1].kind
            expect(args[2], kind)
        elif comparison:
            expected = args[1].kind if args[0].kind == "missing" else args[0].kind
            for arg in args:
                expect(arg, expected)
            kind = "boolean"
        else:
            logic = op in ("and", "or", "not")
            expected = "boolean" if logic else {"days": "date", "date": "text", "concat": "text"}.get(op, "number")
            for arg in args:
                expect(arg, expected)
            kind = "boolean" if logic else {"date": "date", "concat": "text"}.get(op, "number")
            if op in ("abs", "round") or (op == "div" and args[1].unit is None):
                unit = args[0].unit
            if op == "mul" and len(units) == 1:
                unit = units[0]
        return _Node(kind, unit, work, height, any(a.view for a in args))

    for name in rules:
        charge(rule(name).work)
    for name, spec in tables.items():
        rows = data[name]["rows"]
        for column, formula in spec.get("columns", {}).items():
            f = field(name, column)
            require(column != spec["key"] and all(column not in r for r in rows), "Column overwrites data")
            node = visit(formula["expr"], name)
            expect(node, f["type"])
            require(all(u in (None, f.get("unit")) for u in (formula.get("unit"), node.unit)), "Invalid column unit")
            charge(node.work * max(1, len(rows)))

    evidence = live.get("evidence", {}).get("pages", [])
    sizes = [length(text) for text in evidence]
    require(max(sizes, default=0) <= 65536 and sum(sizes) <= 1_000_000, "Evidence exceeds text limit")
    for name, spec in bindings.items():
        block = blocks[name]
        kind, dataset = block["type"], block.get("dataset")
        if "when" in spec:
            expect(rule(spec["when"]), "boolean")
        if "progress" in spec:
            require(kind == "progress", "Expected a progress block")
            expect(rule(spec["progress"]), "number")
        if "differences" in spec:
            require(kind == "table" and block.get("compare"), "Expected a comparable table")
            expect(rule(spec["differences"]), "boolean")
        if "view" in spec:
            require(kind == "chart", "Expected a chart")
        if "where" in spec:
            require(kind == "table", "Expected a table")
            node = visit(spec["where"], dataset, True)
            expect(node, "boolean")
            charge(node.work * max(1, len(data[dataset]["rows"])))
        if "startField" in spec:
            f = field(dataset, spec["startField"])
            require(kind == "chart" and f["type"] == "number" and
                    f.get("unit") == field(dataset, block["chart"]["value"]).get("unit"), "Invalid chart interval")
        if "step" in spec:
            require(kind == "input" and block["inputKind"] == "range", "Expected a range")
            low, high, step = block["minimum"], block["maximum"], spec["step"]
            start = Decimal(block.get("initial") or "0")
            require(low == int(low) and high == int(high) and (high-low) % step == 0 and
                    (high-low) / step <= 10000 and (not block.get("initial") or
                    start == start.to_integral_value() and (int(start) - low) % step == 0), "Invalid range step")
        if "cite" in spec:
            page, quote = spec["cite"]["page"], spec["cite"]["quote"]
            require(kind in ("text", "chart", "progress") and page <= len(evidence) and
                    quote.strip() and length(quote) <= 2000, "Invalid citation")
            text = " ".join(evidence[int(page)-1].split())
            charge(length(text))
            require(" ".join(quote.split()) in text, "Citation not found")
        if "artwork" in spec or "export" in spec:
            require(kind == "text", "Expected a text block")
            require(all(len(band["points"]) % 2 == 0 for band in spec.get("artwork", [])), "Invalid polygon")
        if kind == "text":
            require("spans" not in block or "{{" not in block["text"], "Formula placeholders require plain text")
            for ref in re.findall(r"\{\{([a-zA-Z0-9_-]+)\}\}", block.get("title", "") + " " + block["text"]):
                rule(ref)
                charge(32)
