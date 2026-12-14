// Compare cold profiles using the final HTML and synthetic, locally generated input.
import { chromium } from "@playwright/test";
import { readFileSync, writeFileSync, mkdirSync, statSync } from "node:fs";
import { brotliCompressSync, constants } from "node:zlib";
import { pathToFileURL } from "node:url";
import { strict as assert } from "node:assert";
const url = pathToFileURL(process.argv[2] || "dist/Dinter.html").href;
const enc = (raw) =>
  brotliCompressSync(raw, { params: { [constants.BROTLI_PARAM_QUALITY]: 2 } });
function make(count) {
  const h = Buffer.alloc(21),
    n = Buffer.alloc(4),
    rows = [n],
    parts = [h];
  h.write("DINT\r\n\x1a\n");
  h[8] = 1;
  n.writeUInt32LE(1 + count);
  const add = (name, data) => {
    const z = enc(data),
      d = Buffer.alloc(10 + name.length);
    d.writeUInt16LE(name.length);
    d.write(name, 2);
    d.writeUInt32LE(data.length, name.length + 2);
    d.writeUInt32LE(z.length, name.length + 6);
    rows.push(d);
    parts.push(z);
  };
  const blocks = [{ type: "text", text: "Prueba de apertura" }];
  for (let i = 0; i < count; i++) {
    const a = Buffer.alloc(21 * 1024 * 1024);
    readFileSync("example/recursos/sombra.wav").copy(a);
    a.writeUInt32LE(a.length - 8, 4);
    a.writeUInt32LE(a.length - 44, 40);
    const resource = "recursos/" + i + ".wav";
    add(resource, a);
    blocks.push({
      type: "audio",
      resource,
      text: "Silencio",
      title: "Clip " + i,
    });
  }
  add(
    "manifest.json",
    Buffer.from(
      JSON.stringify({
        version: 2,
        format: "interactive-document",
        title: "Test",
        pages: [{ id: "p", title: "Test", blocks }],
      }),
    ),
  );
  const dir = Buffer.concat(rows);
  h.writeUInt32LE(
    parts.reduce((v, p) => v + p.length, 0),
    9,
  );
  h.writeUInt32LE(dir.length, 17);
  return Buffer.concat([...parts, enc(dir)]);
}
const b = await chromium.launch();
const results = {
  browser: b.version(),
  platform: process.platform,
  size: statSync(new URL(url)).size,
};
try {
  for (const [id, file] of [
    ["umbra", null],
    ["small", make(0)],
    ["expanded63MiB", make(3)],
  ]) {
    const measurements = [];
    for (let i = 0; i < 5; i++) {
      const page = await b.newPage({ offline: true });
      const net = [];
      page.on("request", (req) => {
        if (/^https?:/.test(req.url())) net.push(req.url());
      });
      let start = performance.now();
      await page.goto(url);
      await page.locator("article img").first().waitFor();
      if (file) {
        start = performance.now();
        await page
          .locator("body>input[type=file]")
          .setInputFiles({
            name: "test.dint",
            mimeType: "application/octet-stream",
            buffer: file,
          });
        await page.locator("article h1").waitFor();
      }
      const ms = Math.round(performance.now() - start);
      const heap = await page.evaluate(
        () => performance.memory?.usedJSHeapSize,
      );
      assert.deepEqual(net, []);
      assert.equal(page.url(), url);
      measurements.push({ ms, heap });
      await page.close();
    }
    measurements.sort((a, b) => a.ms - b.ms);
    results[id] = {
      median: measurements[2].ms,
      worst: measurements[4].ms,
      measurements,
    };
  }
} finally {
  await b.close();
}
mkdirSync("artifacts", { recursive: true });
writeFileSync("artifacts/bench.json", JSON.stringify(results, null, 2));
console.log(results);
assert.ok(results.size < 2500000);
assert.ok(
  results.umbra.median < 3000 &&
    results.small.median < 2000 &&
    results.expanded63MiB.median < 10000,
  "Check the regression on a quiet machine",
);
