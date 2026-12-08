import argparse
import hashlib
import json
import re
import unicodedata
from pathlib import Path
from struct import pack

import brotli
import pymupdf


def visual_rows(page):
    rows = []
    for word in sorted(page.get_text("words"), key=lambda item: (item[3], item[0])):
        x0, y0, x1, y1, value, *_ = word
        matching = next((row for row in reversed(rows[-8:]) if abs(row[0] - y1) <= 2), None)
        if matching is None:
            matching = (y1, [])
            rows.append(matching)
        matching[1].append((x0, y0, x1, y1, value))
    for _, words in rows:
        words.sort()
        yield {
            "text": " ".join(word[4] for word in words),
            "box": normalized(page, min(w[0] for w in words), min(w[1] for w in words),
                              max(w[2] for w in words), max(w[3] for w in words)),
        }


def normalized(page, left, top, right, bottom):
    return [round(max(0, min(1, value)), 6) for value in
            (left / page.rect.width, top / page.rect.height, right / page.rect.width, bottom / page.rect.height)]


def folded(value):
    value = unicodedata.normalize("NFKD", value.casefold())
    return re.sub(r"\W+", " ", "".join(c for c in value if not unicodedata.combining(c))).strip()


def build_index(pages, index_pages):
    index = [{"title": "Portada", "page": 1}]
    if index_pages:
        index.append({"title": "Índice original", "page": index_pages[0]})
    for source in index_pages:
        if not 1 <= source <= len(pages):
            raise ValueError(f"Página de índice fuera del documento: {source}.")
        for line in pages[source - 1]["rows"]:
            match = re.fullmatch(r"(.+?)\s*\.{3,}\s*(\d{1,2})", line["text"])
            if not match:
                continue
            label, page = match[1].strip(), int(match[2])
            if not 1 <= page <= len(pages):
                raise ValueError(f"Destino de índice fuera del documento: {page}.")
            needle = folded(re.sub(r"^(?:[IVX]+|\d+(?:\.\d+)*)\.\s+", "", label))
            found = next((row for row in pages[page - 1]["rows"] if needle and needle in folded(row["text"])), None)
            entry = {"title": label, "page": page, "sourcePage": source, "sourceBox": line["box"]}
            if found:
                entry["targetBox"] = found["box"]
            index.append(entry)
    if index_pages and len(index) == 2:
        raise ValueError("No se reconocieron entradas en las páginas seleccionadas para el índice.")
    return index


def publish(source, destination, title, index_pages):
    if destination.suffix.lower() != '.dint':
        raise ValueError('El archivo de destino debe tener la extensión .dint.')
    destination.parent.mkdir(exist_ok=True, parents=True)
    with pymupdf.open(source) as pdf:
        if not 1 <= len(pdf) <= 2000:
            raise ValueError("Se admiten de 1 a 2000 páginas.")
        pages = []
        directory = bytearray(pack("<i", len(pdf) + 1))
        total = 0

        def write_entry(file, name, data):
            nonlocal total
            encoded = brotli.compress(data, quality=4)
            total += len(data)
            if total > 512 * 1024**2 or file.tell() + len(encoded) > 256 * 1024**2:
                raise ValueError("El documento supera el tamaño admitido.")
            file.write(encoded)
            name = name.encode("utf-8")
            directory.extend(pack("<H", len(name)) + name + pack("<ii", len(data), len(encoded)))

        file = destination.open("xb")
        try:
            with file:
                file.write(b"DINT\r\n\x1a\n\x01" + bytes(12))
                for number, page in enumerate(pdf, 1):
                    name = f"paginas/{number:03d}.png"
                    display = page.get_pixmap(dpi=168, colorspace=pymupdf.csRGB, alpha=False, annots=True)
                    image = display.tobytes("png")
                    if len(image) > 24_000_000 or display.width > 4500 or display.height > 6000:
                        raise ValueError(f"Página {number} demasiado grande.")
                    write_entry(file, name, image)
                    pages.append({
                        "image": name, "width": display.width, "height": display.height,
                        "rows": list(visual_rows(page)),
                    })
                manifest = {
                    "format": "interactive-document", "version": 2, "mode": "fixed-layout",
                    "title": title, "sourceSha256": hashlib.sha256(source.read_bytes()).hexdigest(),
                    "pages": pages, "index": build_index(pages, index_pages),
                }
                manifest_bytes = json.dumps(manifest, ensure_ascii=False).encode("utf-8")
                if len(manifest_bytes) > 12 * 1024**2:
                    raise ValueError("El manifiesto supera el tamaño admitido.")
                write_entry(file, "manifest.json", manifest_bytes)
                offset = file.tell()
                file.write(brotli.compress(directory, quality=4))
                if file.tell() > 256 * 1024**2:
                    raise ValueError("El documento supera el tamaño admitido.")
                file.seek(9)
                file.write(pack("<qi", offset, len(directory)))
        except BaseException:
            destination.unlink()
            raise
    print(f"{len(pages)} páginas · {len(manifest['index'])} entradas · {destination.stat().st_size:,} bytes")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("source", type=Path)
    parser.add_argument("destination", type=Path)
    parser.add_argument("--title", required=True)
    parser.add_argument("--index-pages", type=int, nargs="+", default=[])
    args = parser.parse_args()
    publish(args.source, args.destination, args.title, args.index_pages)
