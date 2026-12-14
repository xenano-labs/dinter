import { BrotliDecStream, initSync } from "brotli-dec-wasm/web";
import validate from "../.generated/validator.cjs";
import { Block, Manifest, MAX, MiB, walk, Link } from "./model";
import Decimal from "decimal.js";
Decimal.set({ precision: 64 });

function check(test: unknown, reason = "invalid"): asserts test {
  if (!test) throw Error(reason);
}
const decode = (a: Uint8Array) =>
  new TextDecoder("utf-8", { fatal: true, ignoreBOM: true }).decode(a);
function expand(bytes: Uint8Array, size: number) {
  check(size > 0 && bytes.length <= size + 65536);
  const stream = new BrotliDecStream();
  try {
    // One extra byte detects expansion beyond the declared limit without unbounded allocation.
    const result = stream.decompress(bytes, size + 1);
    try {
      check(result.code === 1 && result.input_offset === bytes.length);
      const out = result.buf;
      check(out.length === size);
      return out;
    } finally {
      result.free();
    }
  } finally {
    stream.free();
  }
}
function media(name: string, a: Uint8Array) {
  const view = new DataView(a.buffer, a.byteOffset, a.length);
  const ascii = (start: number, n: number) =>
    String.fromCharCode(...a.subarray(start, start + n));
  if (/\.mp4$/i.test(name)) {
    check(
      a.length >= 12 && ascii(4, 4) === "ftyp" && view.getUint32(0) <= a.length,
    );
    return "video/mp4";
  }
  if (/\.wav$/i.test(name)) {
    check(
      ascii(0, 4) === "RIFF" &&
        ascii(8, 8) === "WAVEfmt " &&
        ascii(36, 4) === "data" &&
        view.getUint32(4, true) === a.length - 8 &&
        view.getUint32(40, true) === a.length - 44,
    );
    const channels = view.getUint16(22, true),
      rate = view.getUint32(24, true);
    check(
      view.getUint16(20, true) === 1 &&
        [1, 2].includes(channels) &&
        rate >= 8000 &&
        rate <= 48000 &&
        view.getUint16(34, true) === 16,
    );
    return "audio/wav";
  }
  let w = 0,
    h = 0;
  const png = /\.png$/i.test(name);
  if (png) {
    check(
      view.getUint32(0) === 0x89504e47 &&
        view.getUint32(4) === 0x0d0a1a0a &&
        ascii(12, 4) === "IHDR",
    );
    w = view.getUint32(16);
    h = view.getUint32(20);
  } else {
    check(/\.jpe?g$/i.test(name) && view.getUint16(0) === 0xffd8);
    for (let i = 2; i < a.length;) {
      check(a[i++] === 255);
      while (a[i] === 255) i++;
      const marker = a[i++],
        len = view.getUint16(i);
      check(len >= 2 && i + len <= a.length);
      if ([192, 193, 194].includes(marker)) {
        h = view.getUint16(i + 3);
        w = view.getUint16(i + 5);
        break;
      }
      i += len;
    }
  }
  check(w && h && w <= 16000 && h <= 16000 && w * h <= 48000000);
  return png ? "image/png" : "image/jpeg";
}
function unpack(bytes: Uint8Array) {
  const view = new DataView(bytes.buffer);
  check(bytes.length <= MAX, "size");
  check(
    bytes.length > 21 && decode(bytes.slice(0, 8)) === "DINT\r\n\x1a\n",
    "format",
  );
  check(bytes[8] === 1, "format");
  const start = Number(view.getBigUint64(9, true)),
    n = view.getUint32(17, true);
  check(start > 21 && start < bytes.length && n <= 8 * MiB);
  const dir = expand(bytes.subarray(start), n);
  const dv = new DataView(dir.buffer, dir.byteOffset, dir.byteLength);
  const count = dv.getUint32(0, true);
  check(count > 0 && count <= 65535);
  let i = 4,
    pos = 21,
    total = 0,
    source = "";
  const resources = new Map<string, Blob>();
  for (let k = 0; k < count; k++) {
    const len = dv.getUint16(i, true);
    i += 2;
    const name = decode(dir.subarray(i, i + len));
    i += len;
    const size = dv.getUint32(i, true),
      packed = dv.getUint32(i + 4, true);
    i += 8;
    const isManifest = name === "manifest.json";
    check(
      (total += size) <= MAX && size <= (isManifest ? 4 : 24) * MiB,
      "size",
    );
    check(packed && pos + packed <= start);
    check(
      isManifest
        ? !source
        : /^recursos\/[a-zA-Z0-9._/-]+$/.test(name) &&
            !name.split("/").some((v) => !v || v === "." || v === "..") &&
            !resources.has(name),
    );
    const data = expand(bytes.subarray(pos, pos + packed), size);
    pos += packed;
    if (isManifest) source = decode(data);
    else
      resources.set(
        name,
        new Blob([data as Uint8Array<ArrayBuffer>], {
          type: media(name, data),
        }),
      );
  }
  check(i === dir.length && pos === start && source);
  return { resources, manifest: parseManifest(source, resources) };
}
// Keep the exact numeric lexemes until the schema has checked their JSON types.
// JSON.parse alone silently overwrites duplicate keys and rounds decimal literals.
function parseManifest(s: string, resources: Map<string, Blob>) {
  const numbers = new WeakMap<object, Map<string, string>>();
  let i = 0;
  const token =
    /[\x20\t\n\r]*("(?:[^"\\]|\\.)*"|-?(?:0|[1-9]\d*)(?:\.\d+)?(?:[eE][+-]?\d+)?|true|false|null|[{}[\],:])/y;
  function next(): string {
    token.lastIndex = i;
    const m = token.exec(s);
    check(m);
    i = token.lastIndex;
    return m[1];
  }
  function parse(t: string, depth: number, parent?: object, key = ""): unknown {
    check(depth < 96);
    if (t !== "{" && t !== "[") {
      const val = JSON.parse(t);
      if (typeof val === "number") {
        check(parent && Number.isFinite(val) && t.length <= 100);
        if (!numbers.has(parent)) numbers.set(parent, new Map());
        numbers.get(parent)!.set(key, t);
      }
      return val;
    }
    const arr = t === "[",
      end = arr ? "]" : "}";
    const node = arr ? [] : Object.create(null);
    let a = next();
    if (a === end) return node;
    for (;;) {
      let k: string;
      if (arr) k = String(node.length);
      else {
        check(a.startsWith('"'));
        k = JSON.parse(a);
        check(!Object.hasOwn(node, k) && next() === ":");
        a = next();
      }
      node[k] = parse(a, depth + 1, node, k);
      a = next();
      if (a === end) return node;
      check(a === ",");
      a = next();
    }
  }
  const doc = parse(next(), 0) as Manifest;
  check(
    /^[\x20\t\n\r]*$/.test(s.slice(i)) &&
      !s.startsWith("\ufeff") &&
      doc?.version === 2,
    "format",
  );
  check(validate(doc) && doc.title.trim());
  const ids = new Map<string, Block>(),
    pages = new Set<string>(),
    used = new Set<string>();
  const options = new WeakMap<Block, Set<string>>();
  function exact(o: object, k: string) {
    const d = new Decimal(numbers.get(o)!.get(k)!);
    check(
      d.isFinite() &&
        d.dp() <= 28 &&
        d
          .abs()
          .mul(new Decimal(10).pow(d.dp()))
          .lte("79228162514264337593543950335"),
    );
    return d.toFixed();
  }
  for (const data of Object.values(doc.data ?? {})) {
    const fields = new Map(data.fields.map((f) => [f.id, f.type]));
    check(fields.size === data.fields.length);
    for (const row of data.rows) {
      for (const [k, v] of Object.entries(row)) {
        const kind = fields.get(k);
        check(
          kind &&
            (v === null || typeof v === (kind === "text" ? "string" : kind)),
        );
        if (typeof v === "number") row[k] = exact(row, k);
      }
    }
  }
  for (const page of doc.pages) {
    check(!pages.has(page.id) && page.title.trim());
    pages.add(page.id);
    walk(page.blocks, (b) => {
      if (b.id) {
        check(!ids.has(b.id));
        ids.set(b.id, b);
      }
      if (b.resource) {
        const file = resources.get(b.resource);
        check(
          file &&
            ["input", "video", "image", "audio"].includes(b.type) &&
            file.type.startsWith(b.type === "input" ? "image" : b.type),
        );
        used.add(b.resource);
      }
      if (b.type === "tabs")
        check(
          b.blocks!.every((t) => t.type === "group" && t.title?.trim()) &&
            (b.default ?? 0) < b.blocks!.length,
        );
      if (b.type === "selector") {
        check((b.default ?? 0) < b.options!.length);
        const types = new Set<string>();
        options.set(b, types);
        for (const option of b.options!) {
          if (option.value !== null) types.add(typeof option.value);
          if (typeof option.value === "number")
            option.value = exact(option, "value");
        }
      }
      if (b.type === "progress" || b.inputKind === "range") {
        check(
          b.minimum! < b.maximum! && Number.isFinite(b.maximum! - b.minimum!),
        );
        const v =
          b.type === "progress"
            ? b.value
            : b.initial
              ? Number(b.initial)
              : undefined;
        check(v === undefined || (v >= b.minimum! && v <= b.maximum!));
      }
      if (["number", "range"].includes(b.inputKind!) && b.initial)
        check(
          /^[-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][+-]?\d+)?$/.test(b.initial) &&
            Number.isFinite(Number(b.initial)),
        );
      if (["checkbox", "switch"].includes(b.inputKind!) && b.initial)
        check(["true", "false"].includes(b.initial));
      if (b.inputKind === "range")
        check(b.minimum! >= -1e12 && b.maximum! <= 1e12);
      if (b.spans) check(b.spans.map((s) => s.text).join("") === b.text);
    });
  }
  check(used.size === resources.size);
  function link(item: Link) {
    if (item.page) check(pages.has(item.page));
    if (item.url) {
      const u = new URL(item.url);
      check(
        ["https:", "http:"].includes(u.protocol) && !u.username && !u.password,
      );
    }
  }
  function fields(b?: Block) {
    check(b?.dataset && doc.data && Object.hasOwn(doc.data, b.dataset));
    return new Map(doc.data[b.dataset].fields.map((f) => [f.id, f.type]));
  }
  for (const page of doc.pages)
    walk(page.blocks, (b) => {
      link(b);
      b.spans?.forEach(link);
      if (b.type === "table") {
        const f = fields(b);
        for (const k of [...(b.columns ?? []), ...(b.details ?? [])])
          check(f.has(k));
        for (const filter of b.filters ?? []) {
          const src = ids.get(filter.selector),
            type = f.get(filter.field);
          check(
            type && src && (src.type === "input" || src.type === "selector"),
          );
          if (src.type === "selector")
            check(
              [...options.get(src)!].every(
                (t) => t === (type === "text" ? "string" : type),
              ),
            );
          else
            check(
              type ===
                (["checkbox", "switch"].includes(src.inputKind!)
                  ? "boolean"
                  : ["number", "range"].includes(src.inputKind!)
                    ? "number"
                    : "text"),
            );
        }
      }
      if (b.type === "metric") {
        const table = ids.get(b.table!);
        check(
          table?.type === "table" &&
            (b.operation === "count" ||
              fields(table).get(b.field!) === "number"),
        );
      }
      if (b.chart) {
        const f = fields(b);
        check(
          f.get(b.chart.category) === "text" &&
            f.get(b.chart.value) === "number",
        );
      }
    });
  return doc;
}
self.onmessage = async ({ data }: { data: ArrayBuffer }) => {
  try {
    initSync({ module: Uint8Array.from(atob(WASM), (c) => c.charCodeAt(0)) });
    const hash = Array.from(
      new Uint8Array(await crypto.subtle.digest("SHA-256", data)),
      (b) => b.toString(16).padStart(2, "0"),
    ).join("");
    self.postMessage({ ...unpack(new Uint8Array(data)), hash });
  } catch (e) {
    self.postMessage({ error: e instanceof Error ? e.message : "invalid" });
  }
};
