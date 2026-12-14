import { test, expect } from "@playwright/test";
import { readFileSync, mkdirSync } from "node:fs";
import { pathToFileURL } from "node:url";
import { brotliCompressSync } from "node:zlib";
const dist = process.env.DINTER_TEST_DIST || "dist";
const portable = pathToFileURL(dist + "/Dinter.html").href;
const view = "http://127.0.0.1:4189/view/";
const btn = (page, name) => page.getByRole("button", { name, exact: true });
const path = dist + "/Umbra.dint";
const upload = (page, file) =>
  page.locator("body > input[type=file]").setInputFiles(file);
const ready = (page) => expect(page.locator("article img")).toBeVisible();
mkdirSync("artifacts", { recursive: true });
function fixture(manifest) {
  const name = Buffer.from("manifest.json"),
    raw = Buffer.from(manifest),
    data = brotliCompressSync(raw);
  const d = Buffer.alloc(14 + name.length);
  d.writeUInt32LE(1);
  d.writeUInt16LE(name.length, 4);
  name.copy(d, 6);
  d.writeUInt32LE(raw.length, 6 + name.length);
  d.writeUInt32LE(data.length, 10 + name.length);
  const h = Buffer.alloc(21);
  h.write("DINT\r\n\x1a\n");
  h[8] = 1;
  h.writeUInt32LE(21 + data.length, 9);
  h.writeUInt32LE(d.length, 17);
  return {
    name: "new.dint",
    mimeType: "application/octet-stream",
    buffer: Buffer.concat([h, data, brotliCompressSync(d)]),
  };
}
test("portable · offline · comparison · media · search", async ({
  page,
  context,
  browserName,
}) => {
  const requests = [],
    errors = [];
  page.on("request", (req) => {
    if (/^https?:/.test(req.url())) requests.push(req.url());
  });
  page.on("pageerror", (err) => errors.push(err.message));
  await context.setOffline(true);
  await page.goto(portable);
  await ready(page);
  expect(page.url()).toBe(portable);
  await upload(page, path);
  await expect(page.locator(".loading")).toBeHidden();
  await expect(page.locator("strong.metric")).toHaveText(["6", "146 s"]);
  await page.screenshot({ path: "artifacts/desktop-" + browserName + ".png" });
  await page.locator("select").selectOption({ label: "Costa" });
  await expect(page.locator("strong.metric")).toHaveText(["2", "98 s"]);
  await page.getByRole("checkbox").first().check();
  await page.getByRole("checkbox").last().check();
  await page.getByRole("button", { name: /Comparar/ }).click();
  await expect(page.locator(".compare")).toContainText("Cala Bruma");
  await page.screenshot({ path: "artifacts/compare-" + browserName + ".png" });
  await btn(page, "Cerrar").click();
  await btn(page, "Página siguiente").click();
  for (const [kind, duration] of [
    ["audio", 8],
    ["video", 7],
  ]) {
    const outcome = await page.waitForFunction(
      (k) => {
        const m = document.querySelector(k);
        return m?.duration
          ? "play"
          : document.querySelector("." + k + " .error")
            ? "fallback"
            : false;
      },
      kind,
      { timeout: 10000 },
    );
    if ((await outcome.jsonValue()) === "play") {
      const media = page.locator(kind);
      expect(await media.evaluate((m) => m.duration)).toBeCloseTo(duration, 1);
      await media.evaluate(async (m) => {
        await m.play();
        m.pause();
      });
      console.log(browserName, kind, "playback");
    } else {
      console.log(browserName, kind, "decoder unavailable");
      if (kind === "audio" && browserName !== "webkit")
        throw Error("WAV playback unavailable");
      await expect(page.locator("." + kind + " a[download]")).toBeVisible();
    }
  }
  await btn(page, "Totalidad").click();
  await page.screenshot({
    path: "artifacts/media-" + browserName + ".png",
    animations: "disabled",
  });
  await btn(page, "Buscar").click();
  await page.locator("dialog input").fill("impresion");
  await page.locator("dialog .item").first().click();
  await expect(page.locator("textarea")).toBeVisible();
  await page.locator("textarea").fill("privado");
  await btn(page, "Lectura inmersiva").click();
  await expect(page.locator(".topbar")).toBeHidden();
  await page.keyboard.press("Escape");
  await expect(page.locator(".topbar")).toBeVisible();
  await btn(page, "Volver").click();
  await expect(
    page.getByRole("heading", { name: "Siete segundos de sombra" }),
  ).toBeVisible();
  expect(requests).toEqual([]);
  expect(errors).toEqual([]);
});
test("hosted in a subdirectory · phone and tablet", async ({
  page,
  browserName,
}) => {
  await page.goto(view + "#src=/Umbra.dint");
  await ready(page);
  expect(page.url()).toBe(view + "#src=/Umbra.dint");
  for (const width of [320, 390, 768, 1440]) {
    await page.setViewportSize({ width, height: 844 });
    await page.waitForTimeout(220);
    expect(
      await page.evaluate(() => document.documentElement.scrollWidth),
    ).toBeLessThanOrEqual(width);
    await page.screenshot({
      path: "artifacts/" + width + "-" + browserName + ".png",
    });
  }
});
test("bookmarks survive a rename and transfer without the document inside", async ({
  page,
  browser,
  browserName,
}, info) => {
  await page.goto(portable);
  await ready(page);
  await btn(page, "Página siguiente").click();
  await btn(page, "Marcadores").click();
  await btn(page, "Añadir marcador").click();
  const download = page.waitForEvent("download");
  await btn(page, "Exportar marcadores").click();
  const saved = info.outputPath("marks.json");
  await (await download).saveAs(saved);
  expect(readFileSync(saved).length).toBeLessThan(800);
  await btn(page, "Cerrar").click();
  await btn(page, "Página siguiente").click();
  await page.reload();
  await expect(page.locator("h1")).toHaveText("Mi cuaderno de campo");
  const fresh = await browser.newPage({ offline: true, locale: "es-ES" });
  await fresh.goto(portable);
  await ready(fresh);
  await upload(fresh, {
    name: "renamed.dint",
    mimeType: "application/octet-stream",
    buffer: readFileSync(path),
  });
  await expect(fresh.locator(".loading")).toBeHidden();
  await btn(fresh, "Marcadores").click();
  for (let n = 0; n < 2; n++) {
    const pick = fresh.locator("dialog input[type=file]");
    await pick.setInputFiles(saved);
    await expect(fresh.locator(".pair")).toHaveCount(1);
  }
  await fresh.locator(".pair .item").click();
  await expect(fresh.locator("h1")).toHaveText("Siete segundos de sombra");
  await fresh.close();
});
test("rejects broken packages and restores valid state", async ({ page }) => {
  await page.goto(view + "#src=/missing.dint");
  await expect(page.locator(".error")).toBeVisible();
  await upload(page, path);
  await ready(page);
  const duplicate =
    '{"title":"a","title":"b","version":2,"format":"interactive-document","pages":[{"id":"p","title":"p","blocks":[{"type":"text","text":"ok"}]}]}';
  for (const file of [
    fixture(duplicate),
    fixture(
      duplicate
        .replace('"title":"a",', "")
        .replace('"type":"text"', '"type":"unknown"'),
    ),
    {
      name: "bad.dint",
      mimeType: "application/octet-stream",
      buffer: Buffer.concat([readFileSync(path), Buffer.from("!")]),
    },
  ]) {
    await upload(page, file);
    await expect(page.locator(".loading")).toBeHidden();
    await expect(page.locator(".notice")).toBeVisible();
    await ready(page);
    await page.locator(".notice").evaluate((n) => (n.hidden = true));
  }
  const numeric = {
    format: "interactive-document",
    version: 2,
    title: "Test",
    pages: [
      {
        id: "p",
        title: "Datos",
        blocks: [
          {
            type: "table",
            id: "t",
            title: "Total",
            dataset: "x",
            search: true,
            sort: true,
          },
          {
            type: "metric",
            title: "Suma",
            operation: "sum",
            table: "t",
            field: "v",
          },
        ],
      },
    ],
    data: {
      x: {
        fields: [{ id: "v", type: "number", label: "Importe" }],
        rows: [{ v: 0.1 }, { v: 0.2 }, { v: 9007199254740991 }],
      },
    },
  };
  await upload(
    page,
    fixture(
      JSON.stringify(numeric).replace("9007199254740991", "9007199254740993"),
    ),
  );
  await expect(page.locator("article h1")).toHaveText("Datos");
  await expect(page.locator("strong.metric")).toHaveText(
    "9.007.199.254.740.993,3",
  );
  await page.locator("input[type=search]").fill("0,");
  await expect(page.locator("strong.metric")).toHaveText("0,3");
});
test("cross-origin API · deny, invalidate and approve one request", async ({
  page,
  context,
}) => {
  await page.goto("http://127.0.0.1:4188/", { waitUntil: "domcontentloaded" });
  await page.waitForFunction(() => window.api !== undefined);
  expect(page.url()).toBe("http://127.0.0.1:4188/");
  const f = page.frameLocator("iframe");
  await expect(f.locator("select")).toBeVisible();
  expect((await page.evaluate(() => window.api.ready())).status).toBe("ready");
  const ask = () =>
    page.evaluate(() => {
      window.reply = window.api.requestShare(["paisaje"]);
    });
  await ask();
  await btn(f, "Rechazar").click();
  expect((await page.evaluate(() => window.reply)).status).toBe("denied");
  await ask();
  await expect(btn(f, "Revisar")).toBeVisible();
  await f.locator("select").selectOption({ label: "Costa" });
  expect((await page.evaluate(() => window.reply)).values).toBeUndefined();
  await ask();
  const opened = context.waitForEvent("page");
  await btn(f, "Revisar").click();
  const popup = await opened;
  await expect(popup.locator("strong")).toHaveText("http://127.0.0.1:4188");
  await btn(popup, "Enviar una vez").click();
  expect((await page.evaluate(() => window.reply)).values).toEqual({
    paisaje: "Costa",
  });
  await page.evaluate(() => {
    window.reply = window.api.requestShare(["paisaje"]);
    window.api.cancel(window.reply.id);
  });
  expect((await page.evaluate(() => window.reply)).status).toBe("denied");
  expect((await page.evaluate(() => window.api.goTo("cuaderno"))).status).toBe(
    "ok",
  );
  await expect(f.locator("h1")).toHaveText("Mi cuaderno de campo");
  await upload(f, path);
  await expect(f.locator("select")).toBeVisible();
  expect((await page.evaluate(() => window.api.ready())).status).toBe(
    "unavailable",
  );
});

test("all fields, pagination, sorting, nested hit and null values", async ({
  page,
}) => {
  await page.goto(portable);
  await ready(page);
  const kinds = [
    "text",
    "multiline",
    "number",
    "range",
    "date",
    "time",
    "email",
    "tel",
    "url",
    "color",
    "checkbox",
    "switch",
  ];
  const data = {
    points: {
      fields: [
        { id: "v", type: "number", label: "Valor" },
        { id: "k", type: "text", label: "Zona" },
      ],
      rows: Array.from({ length: 15 }, (_, i) => ({
        v: i === 14 ? null : i - 3,
        k: i % 2 ? "A" : "B",
      })),
    },
  };
  const blocks = kinds.map((inputKind) => ({
    type: "input",
    title: inputKind,
    id: "i" + inputKind,
    inputKind,
    ...(inputKind === "range" ? { minimum: 0, maximum: 5 } : {}),
  }));
  blocks.push({
    type: "table",
    title: "Visitas",
    id: "t",
    sort: true,
    compare: true,
    dataset: "points",
    filters: [{ selector: "itext", field: "k" }],
  });
  for (const operation of ["count", "sum", "min", "max", "average"])
    blocks.push({
      type: "metric",
      table: "t",
      title: operation,
      operation,
      field: "v",
    });
  blocks.push({
    type: "chart",
    title: "Serie",
    dataset: "points",
    chart: { category: "k", value: "v", limit: 15 },
  });
  blocks.push({
    type: "section",
    title: "Fuentes",
    blocks: [
      {
        type: "tabs",
        blocks: [
          {
            type: "group",
            title: "Uno",
            blocks: [{ type: "text", text: "Hola" }],
          },
          {
            type: "group",
            title: "Dos",
            blocks: [{ type: "text", text: "Brújula de viaje" }],
          },
        ],
      },
    ],
  });
  await upload(
    page,
    fixture(
      JSON.stringify({
        version: 2,
        format: "interactive-document",
        title: "Pruebas",
        data,
        pages: [{ title: "Campos", id: "one", blocks }],
      }),
    ),
  );
  await expect(page.locator("article h1")).toHaveText("Campos");
  await expect(page.locator(".block.input")).toHaveCount(12);
  const totals = page.locator("strong.metric");
  await expect(totals).toHaveText(["15", "49", "-3", "10", "3,5"]);
  await btn(page, "Filas siguientes").click();
  await expect(page.locator("tbody tr")).toHaveCount(3);
  await btn(page, "Valor ↕").click();
  await btn(page, "Valor ↑").click();
  await expect(page.locator("tbody tr").first()).toContainText("10");
  await page.locator(".input input").first().fill("A");
  await expect(totals).toHaveText(["7", "28", "-2", "10", "4"]);
  await expect(page.locator(".barline")).toHaveCount(15);
  await btn(page, "Buscar").click();
  await page.locator("dialog input").fill("brujula");
  await page.locator("dialog .item").click();
  await expect(
    page.locator("article").getByText("Brújula de viaje"),
  ).toBeVisible();
});
test("unavailable storage and bookmark from a different document", async ({
  page,
}) => {
  await page.addInitScript(() =>
    Object.defineProperty(window, "localStorage", {
      get() {
        throw Error("disabled");
      },
    }),
  );
  await page.goto(view);
  await ready(page);
  await expect(page.locator(".notice")).toHaveText("Solo durante esta sesión");
  await btn(page, "Marcadores").click();
  await btn(page, "Añadir marcador").click();
  await page.locator("dialog input[type=file]").setInputFiles({
    name: "other.json",
    mimeType: "application/json",
    buffer: Buffer.from(
      JSON.stringify({ version: 1, sha256: "other", marks: [] }),
    ),
  });
  await expect(page.locator("dialog .error")).toBeVisible();
  await expect(page.locator(".pair")).toHaveCount(1);
});
test("a temporary file read failure recovers and the original stays intact", async ({
  page,
}) => {
  await page.goto(view + "#src=/missing.dint");
  await expect(page.locator("main .error")).toBeVisible();
  const original = readFileSync(path);
  await page.evaluate(() => {
    File.prototype.arrayBuffer = async () => {
      throw new DOMException("Temporary failure", "NotFoundError");
    };
  });
  await upload(page, path);
  await ready(page);
  expect(readFileSync(path).equals(original)).toBe(true);
});
test("direct link, denied external access and local recovery", async ({
  page,
}) => {
  await page.route("https://files.invalid/**", (route) =>
    route.fulfill({ status: 403, body: "" }),
  );
  await page.goto(view + "#src=https://files.invalid/denied.dint");
  await expect(page.locator("main .error")).toBeVisible();
  await upload(page, path);
  await ready(page);
  expect(page.url()).toBe(view + "#src=https://files.invalid/denied.dint");
});

test("sum across all matches survives pagination and the independent chart stays intact", async ({
  page,
}) => {
  await page.goto(portable);
  await ready(page);
  const rows = [10, 20, 40, ...Array(11).fill(0)].map((v) => ({
    v,
    zone: v === 40 ? "Sur" : "Norte",
  }));
  const blocks = [
    { type: "input", inputKind: "text", title: "Zona", id: "zone" },
    {
      type: "table",
      id: "tbl",
      title: "Tabla",
      dataset: "points",
      filters: [{ selector: "zone", field: "zone" }],
    },
    {
      type: "metric",
      title: "Total",
      operation: "sum",
      table: "tbl",
      field: "v",
    },
    {
      type: "chart",
      title: "Global",
      dataset: "points",
      chart: { category: "zone", value: "v", limit: 14 },
    },
  ];
  await upload(
    page,
    fixture(
      JSON.stringify({
        version: 2,
        format: "interactive-document",
        title: "Serie",
        data: {
          points: {
            fields: [
              { id: "zone", type: "text", label: "Zona" },
              { id: "v", type: "number", label: "Importe" },
            ],
            rows,
          },
        },
        pages: [{ id: "test", title: "Serie", blocks }],
      }),
    ),
  );
  await expect(page.locator("article h1")).toHaveText("Serie");
  const total = page.locator("strong.metric");
  await expect(total).toHaveText("70");
  await page.locator(".input input").fill("Norte");
  await expect(total).toHaveText("30");
  await btn(page, "Filas siguientes").click();
  await expect(page.locator("tbody tr")).toHaveCount(1);
  await expect(total).toHaveText("30");
  await expect(page.locator(".barline")).toHaveCount(14);
  await expect(page.locator(".barline").nth(2)).toContainText("40");
});
test("loads other author-produced v2 documents", async ({ page }) => {
  await page.goto(portable);
  await ready(page);
  for (const [name, title] of [
    ["Dossier-Ribera", "Dossier de proyectos Ribera"],
    ["Informe-Energia", "Informe visual de energía"],
    ["Manual-Puesta-en-Marcha", "Manual de puesta en marcha"],
  ]) {
    await upload(page, "../Examples/presentacion/" + name + ".dint");
    await expect(page.locator(".title")).toHaveText(title);
    await expect(page.locator("article")).toBeVisible();
  }
});
test("untrusted cross-origin parent cannot control the reader", async ({
  page,
}) => {
  const parentUrl = "http://127.0.0.1:4187/untrusted";

  await page.goto(parentUrl);
  expect(page.url()).toBe(parentUrl);
  const iframe = await page.evaluateHandle(async (url) => {
    const frame = document.createElement("iframe");
    frame.src = url;
    document.body.append(frame);
    return frame;
  }, view + "frame.html#src=/Umbra.dint");
  await expect(page.frameLocator("iframe").locator("article")).toBeVisible();
  const result = await page.evaluate(async (frame) => {
    let received = false;
    window.onmessage = (e) => {
      if (e.source === frame.contentWindow) received = true;
    };
    frame.contentWindow.postMessage(
      { protocol: "dinter/1", command: "goTo", id: "first", page: "cuaderno" },
      new URL(frame.src).origin,
    );
    await new Promise((resolve) => setTimeout(resolve, 300));
    return received;
  }, iframe);
  expect(result).toBe(false);
  await expect(page.frameLocator("iframe").locator("select")).toBeVisible();
});
