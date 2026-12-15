# SPDX-License-Identifier: MPL-2.0
"""Read and write the native Dinter container for document models v1, v2 and v3."""

import hashlib
import json
import struct
from collections.abc import Mapping
from dataclasses import dataclass

import brotli

from .contract import (
    DinterError, MANIFEST, MAX_MANIFEST, MAX_PACKAGE, MAX_RESOURCE,
    parse_manifest, require, resource_name, validate_resource,
)


def _check_evidence(manifest, name, content):
    live = manifest.get("live", {})
    if "evidence" in live and name == live["sourcePdf"]:
        require(hashlib.sha256(content).hexdigest() == live["evidence"]["sha256"].lower(),
                "PDF does not match evidence")


__all__ = ["DinterDocument", "DinterError", "pack", "read_package", "formula"]


def formula(expr, unit=None, source=None):
    """Build a declarative v3 formula without executing document code."""
    return {"expr": expr, **({"unit": unit} if unit else {}),
            **({"source": source} if source else {})}

_MAGIC = b"DINT\r\n\x1a\n"
_HEADER = struct.Struct("<8sBQI")
_MAX_INDEX = 8 * 1024**2
_MAX_ENTRIES = 65_535


@dataclass(frozen=True)
class DinterDocument:
    manifest: dict
    manifest_bytes: bytes
    resources: dict[str, bytes]


def _inflate(compressed, size):
    require(0 < len(compressed) <= size + 65_536, "Invalid compressed Dinter length")
    decoder = brotli.Decompressor()
    decoded = bytearray()
    try:
        pending = compressed
        while True:
            limit = min(128 * 1024, size - len(decoded) + 1)
            chunk = decoder.process(pending, output_buffer_limit=limit)
            decoded.extend(chunk)
            require(len(decoded) <= size, "Brotli stream exceeds its declared length")
            if decoder.is_finished():
                break
            require(chunk, "Truncated Brotli stream")
            pending = b""
    except brotli.error as error:
        raise DinterError("Invalid Brotli stream") from error
    require(len(decoded) == size, "Brotli stream does not match its declared length")
    return bytes(decoded)


def _read_index(file):
    require(_HEADER.size < len(file) <= MAX_PACKAGE, "Invalid Dinter package length")
    magic, revision, end, size = _HEADER.unpack_from(file)
    require(magic == _MAGIC and revision == 1, "Expected a native Dinter revision 1 package")
    require(_HEADER.size <= end < len(file) and 4 <= size <= _MAX_INDEX, "Invalid Dinter directory header")
    directory = _inflate(file[end:], size)
    count = struct.unpack_from("<I", directory)[0]
    require(0 < count <= _MAX_ENTRIES, "Invalid Dinter entry count")

    entries = {}
    cursor = 4
    position = _HEADER.size
    total = 0
    for _ in range(count):
        require(cursor + 2 <= len(directory), "Truncated Dinter directory")
        name_size = struct.unpack_from("<H", directory, cursor)[0]
        cursor += 2
        require(name_size and cursor + name_size + 8 <= len(directory), "Invalid Dinter entry name length")
        try:
            name = directory[cursor:cursor + name_size].decode("utf-8")
        except UnicodeError as error:
            raise DinterError("Invalid UTF-8 entry name") from error
        cursor += name_size
        size, packed = struct.unpack_from("<II", directory, cursor)
        cursor += 8
        require((name == MANIFEST or resource_name(name)) and name not in entries,
                f"Invalid or duplicate Dinter entry: {name}")
        total += size
        maximum = MAX_MANIFEST if name == MANIFEST else MAX_RESOURCE
        require(size <= maximum and total <= MAX_PACKAGE and 0 < packed <= size + 65_536
                and position + packed <= end, f"Invalid Dinter entry size: {name}")
        entries[name] = (position, position + packed, size)
        position += packed
    require(cursor == len(directory) and position == end and MANIFEST in entries, "Invalid Dinter directory layout")
    return entries


def read_package(data: bytes | bytearray | memoryview) -> DinterDocument:
    """Read package bytes, preserving the original manifest bytes and every resource."""
    file = memoryview(data).cast("B")
    entries = _read_index(file)

    def read(name):
        start, end, size = entries[name]
        return _inflate(file[start:end], size)

    raw = read(MANIFEST)
    manifest, expected = parse_manifest(raw)
    require(entries.keys() == expected | {MANIFEST}, "Package resources do not match the manifest")
    resources = {}
    for name in sorted(expected):
        content = read(name)
        validate_resource(name, content)
        _check_evidence(manifest, name, content)
        resources[name] = content
    return DinterDocument(manifest, raw, resources)


def pack(manifest: dict | bytes, resources: Mapping[str, bytes] | None = None) -> bytes:
    """Write a native .dint from a manifest and an exact mapping of resource paths to bytes."""
    raw = manifest if isinstance(manifest, bytes) else json.dumps(
        manifest, ensure_ascii=False, allow_nan=False, separators=(",", ":")
    ).encode("utf-8")
    parsed, expected = parse_manifest(raw)
    assets = {} if resources is None else resources
    require(set(assets) == expected, "Supplied resources do not match the manifest")
    require(len(assets) + 1 <= _MAX_ENTRIES, "Too many Dinter entries")
    files = [(MANIFEST, raw)]
    total = len(raw)
    for name in sorted(expected):
        content = assets[name]
        require(isinstance(content, bytes), f"Expected resource bytes: {name}")
        total += len(content)
        require(total <= MAX_PACKAGE, "Uncompressed package exceeds 64 MiB")
        validate_resource(name, content)
        _check_evidence(parsed, name, content)
        files.append((name, content))

    directory = bytearray(struct.pack("<I", len(files)))
    streams = []
    position = _HEADER.size
    for name, content in files:
        key = name.encode("utf-8")
        require(len(key) <= 65_535 and len(directory) + len(key) + 10 <= _MAX_INDEX, "Dinter directory too large")
        compressed = brotli.compress(content, quality=6)
        streams.append(compressed)
        directory.extend(struct.pack("<H", len(key)))
        directory.extend(key)
        directory.extend(struct.pack("<II", len(content), len(compressed)))
        position += len(compressed)
    index = brotli.compress(bytes(directory), quality=6)
    require(position + len(index) <= MAX_PACKAGE, "Package exceeds 64 MiB")
    return b"".join([_HEADER.pack(_MAGIC, 1, position, len(directory)), *streams, index])
