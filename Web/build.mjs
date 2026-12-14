import { build } from "esbuild";
import {
  readFileSync as read,
  writeFileSync as write,
  mkdirSync,
} from "node:fs";
import { createHash } from "node:crypto";
import Ajv from "ajv/dist/2020.js";
import standalone from "ajv/dist/standalone/index.js";
const json = (f) => JSON.parse(read(f, "utf8"));
const testing = process.argv.includes("--test");
const origins = testing
  ? ["http://127.0.0.1:4188"]
  : (process.env.DINTER_PARENTS || "").split(",").filter(Boolean);
for (const origin of origins) {
  const u = new URL(origin);
  if (
    u.origin !== origin ||
    !(
      u.protocol === "https:" ||
      (u.protocol === "http:" &&
        ["127.0.0.1", "localhost"].includes(u.hostname))
    )
  )
    throw Error("Invalid parent origin");
}
for (const dir of [".generated", "dist", "dist/site"])
  mkdirSync(dir, { recursive: true });
const schema = json("../Spec/manifest.schema.json");
const ajv = new Ajv({
  strict: false,
  strictNumbers: true,
  ownProperties: true,
  code: { source: true },
});
write(".generated/validator.cjs", standalone(ajv, ajv.compile(schema)));
const wasm = read("node_modules/brotli-dec-wasm/pkg/brotli_dec_wasm_bg.wasm");
if (
  createHash("sha256").update(wasm).digest("hex") !==
  "79b29cb1790560f0a0f32b4a31d935e2782875e4a367fde23c81d986b327ec3f"
)
  throw Error("Review decoder before changing its pinned digest");
const example = read("example/Umbra.dint");
const license = Object.entries({
  "brotli-dec-wasm": "LICENSE-MIT.txt",
  "decimal.js": "LICENCE.md",
  ajv: "LICENSE",
  "fast-deep-equal": "LICENSE",
})
  .map(
    ([m, file]) =>
      m +
      " " +
      json("node_modules/" + m + "/package.json").version +
      "\n" +
      read("node_modules/" + m + "/" + file, "utf8"),
  )
  .join("\n\n");
const bundle = async (entry, define = {}, format = "iife") =>
  (
    await build({
      entryPoints: ["src/" + entry + ".ts"],
      target: "es2022",
      write: false,
      platform: "browser",
      format,
      bundle: true,
      minify: true,
      define: Object.fromEntries(
        Object.entries(define).map(([k, v]) => [k, JSON.stringify(v)]),
      ),
      supported: { "inline-script": true },
      logOverride: { "empty-import-meta": "silent" },
    })
  ).outputFiles[0].text;
const worker = await bundle("reader", { WASM: wasm.toString("base64") });
const css = read("src/style.css", "utf8");
for (const hosted of [false, true]) {
  const script = await bundle("app", {
    WORKER_SOURCE: worker,
    EXAMPLE: example.toString("base64"),
    HOSTED: hosted,
    ALLOWED_PARENTS: hosted ? origins : [],
  });
  const hash = createHash("sha256").update(script).digest("base64");
  const csp =
    "default-src 'none'; script-src 'sha256-" +
    hash +
    "' 'wasm-unsafe-eval'; style-src 'unsafe-inline'; img-src blob: data:; media-src blob:; worker-src blob:; connect-src " +
    (hosted ? "'self' https:" : "'none'") +
    "; object-src 'none'; base-uri 'none'; form-action 'none'";
  const html =
    '<!doctype html><html lang="es"><head><meta charset="utf-8"><meta http-equiv="Content-Security-Policy" content="' +
    csp +
    '"><meta name="viewport" content="width=device-width, initial-scale=1"><meta name="referrer" content="no-referrer"><link rel="icon" href="data:,"><title>Dinter</title><style>' +
    css +
    '</style></head><body><div id="boot">Abre este archivo con un navegador que permita ejecutar JavaScript. / Open this file in a browser with JavaScript enabled.</div><script>' +
    script +
    "</script></body></html>\n<!--\n" +
    license.replaceAll("--", "- -") +
    "\n-->";
  if (testing) {
    if (hosted) write(".generated/test.html", html);
  } else write(hosted ? "dist/site/index.html" : "dist/Dinter.html", html);
}
if (testing) process.exit(0);
write("dist/site/dinter.js", await bundle("api", {}, "esm"));
write("dist/site/consent.html", read("src/consent.html"));
write("dist/Umbra.dint", example);
write("dist/THIRD-PARTY.txt", license);
write("dist/site/THIRD-PARTY.txt", license);
write("dist/LICENSE", read("../LICENSE"));
for (const name of [
  "README.md",
  "README.es.md",
  "INTEGRATION.md",
  "COVERAGE.md",
])
  write("dist/" + name, read(name));
console.log(
  "Dinter.html ready. WASM SHA256",
  createHash("sha256").update(wasm).digest("hex"),
);
