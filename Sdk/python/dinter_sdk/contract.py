# SPDX-License-Identifier: MPL-2.0
"""Dinter document and resource rules used by the package codec."""

import json
import math
import re
import struct
from pathlib import Path
from urllib.parse import urlsplit

from jsonschema import Draft202012Validator

MANIFEST = "manifest.json"
MAX_MANIFEST = 4 * 1024**2
MAX_RESOURCE = 24 * 1024**2
MAX_PACKAGE = 64 * 1024**2
_SCHEMA_PATH = Path(__file__).with_name("manifest.schema.json")
if not _SCHEMA_PATH.is_file():
    _SCHEMA_PATH = Path(__file__).resolve().parents[3] / "Spec" / "manifest.schema.json"
_VALIDATOR = Draft202012Validator(json.loads(_SCHEMA_PATH.read_text(encoding="utf-8")))
_STRUCTURE = re.compile(r'"(?:[^"\\]|\\[\s\S])*"|[{}\[\]]')
_SEGMENT = re.compile(r"[A-Za-z0-9._-]+")
_EXTENSIONS = {".png", ".jpg", ".jpeg", ".wav", ".mp4", ".pdf"}


class DinterError(ValueError):
    """The input does not satisfy the Dinter SDK contract."""


def require(condition, message):
    if not condition:
        raise DinterError(message)


def resource_name(name):
    return (isinstance(name, str) and name.startswith("recursos/")
            and Path(name).suffix.lower() in _EXTENSIONS
            and all(part not in {".", ".."} and _SEGMENT.fullmatch(part)
                    for part in name[9:].split("/")))


def _unique_pairs(pairs):
    result = {}
    for key, value in pairs:
        require(key not in result, f"Duplicate JSON property: {key}")
        result[key] = value
    return result


def _finite_float(value):
    number = float(value)
    require(math.isfinite(number), f"Invalid JSON number: {value}")
    return number


def parse_manifest(data):
    require(len(data) <= MAX_MANIFEST, "Manifest exceeds 4 MiB")
    try:
        source = data.decode("utf-8")
        level = 0
        for token in _STRUCTURE.finditer(source):
            token = token.group()
            if token in {"[", "{"}:
                level += 1
                require(level <= 48, "Manifest nesting exceeds 48 levels")
            elif token in {"]", "}"}:
                level -= 1
        manifest = json.loads(source, object_pairs_hook=_unique_pairs,
                              parse_constant=_finite_float, parse_float=_finite_float)
    except DinterError:
        raise
    except (UnicodeError, ValueError, RecursionError) as error:
        raise DinterError("Manifest must be UTF-8 JSON without a BOM") from error
    error = next(_VALIDATOR.iter_errors(manifest), None)
    if error is not None:
        raise DinterError(f"Invalid manifest at {error.json_path}: {error.message}")

    pages = set()
    blocks = {}
    resources = set()
    if name := manifest.get("live", {}).get("sourcePdf"):
        require(resource_name(name), "Invalid PDF path")
        resources.add(name)
    ordered = []

    def collect(items):
        for block in items:
            ordered.append(block)
            if "id" in block:
                identifier = block["id"]
                require(identifier not in blocks, f"Duplicate block ID: {identifier}")
                blocks[identifier] = block
            if "resource" in block:
                name = block["resource"]
                require(resource_name(name), f"Invalid resource path: {name}")
                resources.add(name)
            collect(block.get("blocks", []))

    for page in manifest["pages"]:
        identifier = page["id"]
        require(identifier not in pages, f"Duplicate page ID: {identifier}")
        pages.add(identifier)
        collect(page["blocks"])

    datasets = manifest.get("data", {})
    field_types = {}
    for identifier, dataset in datasets.items():
        fields = {field["id"]: field["type"] for field in dataset["fields"]}
        require(len(fields) == len(dataset["fields"]), f"Duplicate field in {identifier}")
        for row in dataset["rows"]:
            for name, value in row.items():
                require(name in fields and _matches(value, fields[name]), f"Invalid value in {identifier}.{name}")
        field_types[identifier] = fields
    for block in ordered:
        for item in [block, *block.get("spans", [])]:
            if "page" in item:
                require(item["page"] in pages, f"Unknown page: {item['page']}")
            if "url" in item:
                _validate_url(item["url"])
            if "note" in item:
                try:
                    size = len(item["note"].encode("utf-16-le"))
                except UnicodeEncodeError as error:
                    raise DinterError("Invalid note") from error
                require(manifest["version"] == 3 and size <= 4000 and
                        re.search(r"[^\u0009-\u000D\u0020\u0085\u00A0\u1680\u2000-\u200A\u2028\u2029\u202F\u205F\u3000]", item["note"]), "Invalid note")
        fields = field_types.get(block.get("dataset"), {})
        if "dataset" in block:
            require(block["dataset"] in datasets, f"Unknown dataset: {block['dataset']}")
        if block["type"] == "metric":
            table = blocks.get(block["table"], {})
            require(table.get("type") == "table", f"Unknown table: {block['table']}")
            table_fields = field_types.get(table.get("dataset"), {})
            require(block["operation"] == "count" or table_fields.get(block.get("field")) == "number",
                    f"Metric needs a numeric field: {block.get('field')}")
        if block["type"] == "chart":
            require(fields.get(block["chart"]["category"]) == "text" and fields.get(block["chart"]["value"]) == "number",
                    "Chart requires a text category and a numeric measure")
        if block["type"] != "table":
            continue
        columns = block.get("columns", [])
        for column in [*columns, *block.get("details", [])]:
            require(column in fields, f"Unknown column: {column}")
        require(len(set(columns)) == len(columns), "Duplicate table column")
        for entry in block.get("filters", []):
            control = blocks.get(entry["selector"], {})
            field_type = fields.get(entry["field"])
            if control.get("type") == "selector":
                valid = all(_matches(option["value"], field_type) for option in control["options"])
            else:
                valid = control.get("type") == "input" and _input_type(control["inputKind"]) == field_type
            require(field_type and valid, f"Invalid filter: {entry['selector']}")
    live = manifest.get("live", {})
    rules = live.get("rules", {})
    seen, active = set(), set()

    def visit(expr, depth=1):
        require(depth <= 32, "Live expression nesting exceeds 32")
        if not isinstance(expr, list):
            return
        op = expr[0]
        if op == "visited":
            require(len(expr) == 2 and isinstance(expr[1], str) and expr[1] in pages, "Missing visited page")
        elif op in ("rule", "input"):
            require(len(expr) == 2 and isinstance(expr[1], str), "Invalid reference")
            identifier = expr[1]
            if op == "input":
                require(blocks.get(identifier, {}).get("type") in ("input", "selector"), "Missing control")
                return
            require(identifier in rules and identifier not in active, "Missing or cyclic rule")
            if identifier not in seen:
                active.add(identifier)
                visit(rules[identifier]["expr"], depth + 1)
                active.remove(identifier)
                seen.add(identifier)
        else:
            for child in expr[1:]:
                if isinstance(child, list):
                    visit(child, depth + 1)

    for rule in rules.values():
        visit(rule["expr"])
    for name, spec in live.get("datasets", {}).items():
        require(field_types.get(name, {}).get(spec["key"]) == "text", "Missing text key")
        rows = datasets[name]["rows"]
        keys = set()
        for row in rows:
            key = row.get(spec["key"])
            require(isinstance(key, str) and key.strip() and key not in keys, "Invalid or duplicate key")
            keys.add(key)
        for field, rule in spec.get("columns", {}).items():
            require(field in field_types[name] and all(field not in r for r in rows), "Invalid computed column")
            visit(rule["expr"])
    sounds = set()
    for page in manifest["pages"]:
        cues = [b["id"] for b in page["blocks"] if b["type"] == "audio" and b.get("id")
                and live.get("bindings", {}).get(b["id"], {}).get("sound")]
        require(len(cues) <= 4, "Too many sounds on this page")
        sounds.update(cues)
        for cue in cues:
            anchor = live["bindings"][cue].get("soundAt")
            if anchor:
                require(any(t["type"] == "text" and t.get("id") == anchor for t in page["blocks"]),
                        "Expected a local text anchor")
    for name, spec in live.get("bindings", {}).items():
        require("soundAt" not in spec or "sound" in spec, "Missing sound mode")
        if "sound" in spec:
            require(name in sounds, "Expected a page audio block")
        require(name in blocks, "Unknown binding target")
        for prop in ("when", "progress", "differences"):
            require(prop not in spec or spec[prop] in rules, "Unknown binding rule")
        if "optionsFrom" in spec:
            selector = blocks[name]
            table = blocks.get(spec["optionsFrom"], {})
            filters = [item for item in table.get("filters", []) if item["selector"] == name]
            require(selector["type"] == "selector" and len(selector["options"]) == 1
                    and selector["options"][0]["value"] is None and table.get("type") == "table"
                    and len(filters) == 1 and filters[0]["field"] not in
                    live.get("datasets", {}).get(table["dataset"], {}).get("columns", {}), "Invalid selector source")
        if "view" in spec:
            table = blocks.get(spec["view"], {})
            require(table.get("type") == "table" and table.get("dataset") == blocks[name].get("dataset"),
                    "Invalid chart view")
        if "where" in spec:
            visit(spec["where"])
    return manifest, resources


def _matches(value, field_type):
    if value is None:
        return True
    if field_type == "number":
        return type(value) is int or (type(value) is float and math.isfinite(value))
    return ((field_type == "text" and isinstance(value, str))
            or (field_type == "boolean" and isinstance(value, bool)))


def _input_type(kind):
    if kind in {"number", "range"}:
        return "number"
    return "boolean" if kind in {"checkbox", "switch"} else "text"


def _validate_url(value):
    message = "External links require HTTP or HTTPS without credentials"
    try:
        url = urlsplit(value)
        require(url.scheme in {"http", "https"} and url.hostname and not url.username and not url.password, message)
    except ValueError as error:
        raise DinterError(message) from error


def validate_resource(name, content):
    require(len(content) <= MAX_RESOURCE, f"Resource exceeds 24 MiB: {name}")
    extension = Path(name).suffix.lower()
    if extension == ".pdf":
        require(content.startswith(b"%PDF-") and b"%%EOF" in content[-1024:], "Invalid PDF")
        return
    if extension == ".mp4":
        require(len(content) >= 12 and content[4:8] == b"ftyp", f"Invalid MP4: {name}")
        return
    if extension == ".wav":
        _validate_wave(name, content)
        return
    if extension == ".png":
        require(len(content) >= 33 and content.startswith(b"\x89PNG\r\n\x1a\n\0\0\0\rIHDR"),
                f"Invalid PNG: {name}")
        width, height = struct.unpack_from(">II", content, 16)
    else:
        width, height = _jpeg_dimensions(name, content)
    require(0 < width <= 16_000 and 0 < height <= 16_000 and width * height <= 48_000_000,
            f"Invalid image dimensions: {name}")


def _validate_wave(name, content):
    message = f"Invalid PCM WAV: {name}"
    require(len(content) > 44 and content[:4] == b"RIFF" and content[8:16] == b"WAVEfmt "
            and content[36:40] == b"data", message)
    size = struct.unpack_from("<I", content, 4)[0]
    fmt_size, encoding, channels, rate, byte_rate, frame, bits = struct.unpack_from("<IHHIIHH", content, 16)
    data_size = struct.unpack_from("<I", content, 40)[0]
    require(size == len(content) - 8 and fmt_size == 16 and encoding == 1 and bits == 16
            and data_size == len(content) - 44 and channels in {1, 2} and 8000 <= rate <= 48000
            and frame == channels * 2 and byte_rate == rate * frame and data_size % frame == 0, message)


def _jpeg_dimensions(name, content):
    message = f"Invalid JPEG: {name}"
    require(content.startswith(b"\xff\xd8"), message)
    offset = 2
    while offset + 2 < len(content) and content[offset] == 255:
        while offset < len(content) and content[offset] == 255:
            offset += 1
        if offset + 3 > len(content) or content[offset] in {217, 218}:
            break
        marker = content[offset]
        offset += 1
        length = struct.unpack_from(">H", content, offset)[0]
        if length < 2 or offset + length > len(content):
            break
        if 192 <= marker <= 207 and marker not in {196, 200, 204} and length >= 8:
            height, width = struct.unpack_from(">HH", content, offset + 3)
            return width, height
        offset += length
    raise DinterError(message)
