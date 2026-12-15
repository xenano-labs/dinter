# SPDX-License-Identifier: MPL-2.0
"""Shared structural and semantic cases for the three .dint implementations."""
import copy
import hashlib


def cases():
    body = {"type": "text", "id": "copy", "text": "Night"}
    control = {"type": "input", "id": "n", "title": "Count", "inputKind": "range",
               "minimum": 0, "maximum": 10, "initial": "4"}
    table = {"type": "table", "id": "grid", "title": "Visits", "dataset": "visits"}
    manifest = {
        "format": "interactive-document", "version": 3, "title": "Sample",
        "theme": {"text": {"fontFamily": "Georgia, serif"}},
        "pages": [{"id": "p", "title": "Scene", "blocks": [
            body, control, table,
            {"type": "group", "blocks": [
                {"type": "text", "text": "Time", "style": {"fontFamily": "Courier New, monospace"}},
                {"type": "text", "text": "Place", "style": {"fontFamily": "Helvetica, Arial, sans-serif"}}]}]}],
        "data": {"visits": {"fields": [
            {"id": "key", "label": "ID", "type": "text"},
            {"id": "x", "label": "Hours", "type": "number", "unit": "h"},
            {"id": "y", "label": "Total", "type": "number", "unit": "h"}],
            "rows": [{"key": "A", "x": 4}]}},
        "live": {
            "rules": {"total": {"expr": ["aggregate", "sum", "grid", "y"]},
                      "seen": {"expr": ["visited", "p"]},
                      "sample": {"expr": ["cell", "visits", "A", "x"]}},
            "datasets": {"visits": {"key": "key", "columns": {"y": {"expr": ["mul", ["row", "x"], ["input", "n"]]}}}},
            "bindings": {"n": {"step": 2}, "grid": {"where": ["gt", ["row", "y"], 0]}, "copy": {"when": "seen"}}
        }
    }

    def case(name, node=None, change=None, *, valid=False, structural=False):
        draft = copy.deepcopy(manifest)
        if node is not None:
            node(draft).update(change)
        return {"name": name, "manifest": draft, "valid": valid, "structural": structural}

    def text(doc):
        return doc["pages"][0]["blocks"][0]

    def slider(doc):
        return doc["pages"][0]["blocks"][1]

    def binding(doc):
        return doc["live"]["bindings"]["copy"]

    yield case("plain", valid=True)
    for i, family in enumerate(("Noto Sans, sans-serif", "宋体, serif", "Arial, ", "a,,b", "A#b", "  ",
                                "https://example.org", "A" * 101, "a; b", "a,   ,b")):
        yield case(f"font-{i}", lambda d: d["theme"]["text"], {"fontFamily": family},
                   valid=i < 2, structural=i >= 2)
    yield case("blank-page", lambda d: d["pages"][0], {"title": " \u0085"}, structural=True)
    yield case("spans", text, {"spans": [{"text": "Other"}]})
    yield case("empty-panel", text, {"type": "tabs", "blocks": [body | {"id": "child"}]}, structural=True)
    yield case("tabs-index", text, {"type": "tabs", "default": 1, "blocks": [
        {"type": "group", "title": "Panel", "blocks": [{"type": "text", "text": "A"}]}]})
    yield case("selector-index", text, {"type": "selector", "title": "Choose", "default": 1,
                                        "options": [{"value": None, "label": "Any"}]})
    yield case("progress", text, {"type": "progress", "title": "Time", "minimum": 1, "maximum": 2, "value": 3})
    yield case("checkbox", slider, {"inputKind": "checkbox", "initial": "yes"}, structural=True)
    yield case("comma", slider, {"initial": "3,4"}, structural=True)
    yield case("bounds", slider, {"initial": "12"})
    yield case("step", slider, {"initial": "3"})
    yield case("invalid-range", slider, {"minimum": 11})
    yield case("wrong-unit", lambda d: d["live"]["rules"]["total"], {"unit": "m"})
    yield case("computed-field", lambda d: d["live"]["datasets"]["visits"]["columns"]["y"],
               {"expr": ["rule", "total"]})
    for i, expr in enumerate((["add", 1], ["missing", "no"], ["cell", "visits", "A"], ["not", True, False],
                              ["add", "x", 1], ["if", "a", 1, 0], ["cell", "visits", "B", "x"],
                              ["row", "key"], ["aggregate", "sum", "grid", "*"], ["date", 3],
                              ["cell", "visits", "A", "y"], ["concat", 1], ["input", "grid"])):
        yield case(f"expression-{i}", lambda d: d["live"]["rules"]["sample"], {"expr": expr}, structural=i < 4)
    for i, spec in enumerate(({"progress": "total"}, {"differences": "seen"}, {"where": True}, {"when": "total"},
                              {"view": "grid"}, {"startField": "x"}, {"step": 1}, {"soundAt": "copy"},
                              {"artwork": [{"fill": "#000000", "points": [0] * 7}]})):
        yield case(f"binding-{i}", binding, spec, structural=i == 7)
    yield case("marker", text, {"text": "{{unknown}}"})
    yield case("aggregate-in-filter", lambda d: d["live"]["bindings"]["grid"],
               {"where": ["gt", ["rule", "total"], 0]})
    yield case("offline-video", text, {"type": "video", "url": "https://youtu.be/x.mp4",
                                      "title": "Clip", "offlineBytes": 100})
    pdf = b"%PDF-1.4\n%%EOF"
    for i, (digest, quote) in enumerate(((hashlib.sha256(pdf).hexdigest(), "A B"),
                                        ("0" * 64, "A B"), (hashlib.sha256(pdf).hexdigest(), "Other"))):
        test = case(f"citation-{i}", lambda d: d["live"], {"sourcePdf": "recursos/source.pdf",
                    "evidence": {"pages": ["A\n  B"], "sha256": digest}}, valid=i == 0)
        binding(test["manifest"])["cite"] = {"page": 1, "quote": quote}
        test["pdf"] = pdf.decode()
        yield test
