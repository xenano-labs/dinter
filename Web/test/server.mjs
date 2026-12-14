import { createServer } from "node:http";
import { readFileSync } from "node:fs";
const testing = process.argv.includes("--test");
const dist = process.env.DINTER_TEST_DIST || "dist";
const routes = new Map([
  ["/view/", dist + "/site/index.html"],
  ["/view/consent.html", dist + "/site/consent.html"],
  ["/view/dinter.js", dist + "/site/dinter.js"],
  ["/Umbra.dint", dist + "/Umbra.dint"],
]);
if (testing) routes.set("/view/frame.html", ".generated/test.html");
createServer((req, res) => {
  const file = routes.get(req.url);
  if (!file) {
    res.writeHead(404);
    res.end();
    return;
  }
  res.setHeader(
    "content-type",
    file.endsWith(".html")
      ? "text/html; charset=utf-8"
      : file.endsWith(".js")
        ? "text/javascript"
        : "application/octet-stream",
  );
  if (file.endsWith("dinter.js"))
    res.setHeader("Access-Control-Allow-Origin", "*");
  res.end(readFileSync(file));
}).listen(4189, "127.0.0.1", () => console.log("http://127.0.0.1:4189/view/"));
if (testing)
  createServer((req, res) => {
    res.setHeader("content-type", "text/html");
    res.end("<!doctype html><body></body>");
  }).listen(4187, "127.0.0.1");
if (testing)
  createServer((req, res) => {
    res.setHeader("content-type", "text/html");
    res.end(
      '<iframe width="940" height="760" src="http://127.0.0.1:4189/view/frame.html#src=/Umbra.dint"></iframe><script type="module">import {connect} from "http://127.0.0.1:4189/view/dinter.js";window.api=connect(document.querySelector("iframe"))</script>',
    );
  }).listen(4188, "127.0.0.1");
