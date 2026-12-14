import { MAX, Package, fold } from "./model";
import { Progress, Point } from "./progress";
import { Renderer } from "./render";
import { bridge } from "./bridge";
import { el, btn, en, tr, toast, panel, show, notice, download } from "./ui";
import { display, limit } from "./tables";
document.documentElement.lang = en ? "en" : "es";
const root = document.body,
  topbar = el("header", "topbar"),
  main = el("main"),
  bottom = el("nav", "paging"),
  busy = el("div", "loading");
const title = el("div", "title", "Dinter"),
  file = el("input");
file.type = "file";
file.accept = ".dint";
file.hidden = true;
const openLabel = tr("Abrir archivo", "Open file");
const openButton = btn(
  openLabel,
  () => file.click(),
  "open",
  "primary open",
  true,
);
const logo = el("strong", "logo", "Dinter");

let p: Progress | undefined,
  render: Renderer | undefined,
  share = false;
const revoke = bridge(
  () => (share ? p : undefined),
  (page) => navigate({ page }),
);
const undo: Point[] = [],
  redo: Point[] = [];
const pageName = () =>
  p?.doc.pages.find((page) => page.id === p!.at.page)?.title ?? "";
const immersive = () => {
  if (!p) return;
  panel.close();
  root.classList.toggle("immersive");
  if (root.classList.contains("immersive")) main.focus({ preventScroll: true });
};
main.tabIndex = -1;
const home = btn(tr("Índice", "Contents"), indexPanel, "index");
const search = btn(tr("Buscar", "Search"), searchPanel, "search");
const marks = btn(tr("Marcadores", "Bookmarks"), markPanel, "mark");
const menu = btn(tr("Más opciones", "More options"), options, "more");
const hide = btn(
  tr("Lectura inmersiva", "Immersive reading"),
  immersive,
  "hide",
  "desktop",
);
const exit = btn(
  tr("Mostrar controles", "Show controls"),
  immersive,
  "index",
  "exit",
);
const before = btn(
  tr("Volver", "Back"),
  () => historyMove(undo, redo),
  "back",
  "desktop",
);
const after = btn(
  tr("Adelante", "Forward"),
  () => historyMove(redo, undo),
  "arrow",
  "desktop",
);
const next = btn(tr("Página siguiente", "Next page"), () => step(1), "next");
const prev = btn(
  tr("Página anterior", "Previous page"),
  () => step(-1),
  "prev",
);
const position = btn("1 / 1", indexPanel);
topbar.append(
  home,
  logo,
  title,
  before,
  after,
  search,
  marks,
  hide,
  menu,
  openButton,
);
bottom.append(prev, position, next);
root.replaceChildren(topbar, main, bottom, exit, file, busy, panel, notice);
const controls = [home, before, after, search, marks, hide, menu];
function update() {
  controls.forEach((n) => (n.disabled = !p));
  bottom.hidden = !p;
  if (!p) return;
  const i = p.doc.pages.findIndex((a) => a.id === p!.at.page);
  position.textContent = i + 1 + " / " + p.doc.pages.length;
  position.title = position.ariaLabel =
    pageName() + " · " + position.textContent;
  title.textContent = document.title = p.doc.title;
  title.title = pageName();
  prev.disabled = i <= 0;
  next.disabled = i >= p.doc.pages.length - 1;
  before.disabled = !undo.length;
  after.disabled = !redo.length;
}
let saving = 0;
function remember() {
  if (!p || !render || !main.firstElementChild) return;
  const y = topbar.offsetHeight + 14;
  let at: Point = { page: p.at.page };
  if (scrollY > 5) {
    let best = -Infinity;
    for (const block of main.querySelectorAll<HTMLElement>("[data-path]")) {
      const rect = block.getBoundingClientRect();
      if (rect.height && rect.top <= y + 1 && rect.top >= best) {
        best = rect.top;
        at = {
          page: at.page,
          path: block.dataset.path!,
          offset: Math.min(1, Math.max(0, (y - rect.top) / rect.height)),
        };
      }
    }
  }
  p.at = at;
  p.save();
}
addEventListener(
  "scroll",
  () => {
    clearTimeout(saving);
    saving = window.setTimeout(remember, 200);
  },
  { passive: true },
);
addEventListener("pagehide", remember);
function reveal(at: Point) {
  if (at.path && p!.paths.get(at.path)?.type === "section")
    p!.opened.add(at.path);
  const parts = at.path?.split(".") ?? [];
  for (let i = 1; i < parts.length; i++) {
    const path = parts.slice(0, i).join("."),
      b = p!.paths.get(path);
    if (b?.type === "tabs") p!.tabs.set(path, Number(parts[i]));
    if (b?.type === "section") p!.opened.add(path);
  }
}
function draw(at: Point) {
  panel.close();
  revoke();
  clearTimeout(saving);
  const current = p!,
    page = current.doc.pages.find((v) => v.id === at.page)!;
  current.at = at;
  reveal(at);
  main.replaceChildren(render!.page(page));
  update();
  const dest = at.path
    ? main.querySelector<HTMLElement>('[data-path="' + at.path + '"]')
    : null;
  (dest ?? main).focus({ preventScroll: true });
  const place = () => {
    if (!dest) {
      window.scrollTo(0, 0);
      return;
    }
    const r = dest.getBoundingClientRect();
    window.scrollBy(
      0,
      r.top + (at.offset ?? 0) * r.height - topbar.offsetHeight - 14,
    );
  };
  place();
  if (dest)
    requestAnimationFrame(() => {
      if (dest.isConnected) place();
    });
  current.save();
}
function navigate(at: Point) {
  if (!p) return;
  remember();
  undo.push(p.at);
  if (undo.length > 100) undo.shift();
  redo.length = 0;
  draw(at);
}
function historyMove(from: Point[], to: Point[]) {
  if (p && from.length) {
    remember();
    to.push(p.at);
    draw(from.pop()!);
  }
}
function step(n: number) {
  if (p) {
    const page =
      p.doc.pages[p.doc.pages.findIndex((a) => a.id === p!.at.page) + n];
    if (page) navigate({ page: page.id });
  }
}
function indexPanel() {
  if (!p) return;
  const box = show(tr("Índice", "Contents"), "side");
  box.append(el("p", "muted", p.doc.title));
  p.doc.pages.forEach((v, i) => {
    const b = btn(
      String(i + 1).padStart(2, "0") + "   " + v.title,
      () => navigate({ page: v.id }),
      "",
      "item",
    );
    if (v.id === p!.at.page) b.setAttribute("aria-current", "page");
    box.append(b);
  });
  box.append(
    btn(tr("Marcadores", "Bookmarks"), markPanel, "mark", "item", true),
  );
}
function searchPanel() {
  if (!p) return;
  const box = show(tr("Buscar en el documento", "Search document"), "side"),
    q = el("input"),
    hits = el("div");
  q.type = "search";
  q.placeholder = tr("Texto, páginas y datos", "Text, pages and data");
  q.ariaLabel = q.placeholder;
  box.append(q, hits);
  q.focus();
  q.oninput = () => {
    hits.replaceChildren();
    const query = fold(q.value.trim());
    if (!query) return;
    function match(text: string, at: Point, row?: number, id?: string) {
      const i = fold(text).indexOf(query);
      if (i < 0 || hits.childElementCount >= 80) return;
      hits.append(
        btn(
          text.slice(Math.max(0, i - 34), i + 86),
          () => {
            if (id && row !== undefined) {
              p!.queries.delete(id);
              const table = p!.byId(id)!;
              let index = render!.tables.visible(table).indexOf(row);
              if (index < 0) {
                const data = p!.doc.data![table.dataset!]!;
                const sheet = show(
                  tr(
                    "Fila fuera del filtro actual",
                    "Row outside the current filter",
                  ),
                );
                for (const f of data.fields)
                  sheet.append(
                    el(
                      "p",
                      "",
                      f.label + " · " + display(f, data.rows[row][f.id]),
                    ),
                  );
                return;
              }
              p!.table(id).page = Math.floor(index / limit);
            }
            navigate(at);
            if (id && row !== undefined) {
              const hit = main.querySelector<HTMLElement>(
                '[data-path="' + at.path + '"] tr[data-row="' + row + '"]',
              );
              hit?.focus({ preventScroll: true });
              hit?.scrollIntoView({ block: "center" });
            }
          },
          "",
          "item",
        ),
      );
    }
    for (const v of p!.doc.pages) match(v.title, { page: v.id });
    for (const [path, b] of p!.paths) {
      if (hits.childElementCount >= 80) break;
      const at = { page: path.split(".")[0], path };
      match([b.title, b.text].filter(Boolean).join(" "), at);
      if (b.type === "table") {
        const data = p!.doc.data![b.dataset!]!;
        for (
          let i = 0;
          i < data.rows.length && hits.childElementCount < 80;
          i++
        )
          match(
            data.fields.map((f) => display(f, data.rows[i][f.id])).join(" · "),
            at,
            i,
            b.id,
          );
      }
    }
    if (!hits.childElementCount)
      hits.append(el("p", "", tr("Sin coincidencias", "No results")));
  };
}
function markPanel() {
  if (!p) return;
  remember();
  const current = p;
  const box = show(tr("Marcadores", "Bookmarks"), "side"),
    name = el("input");
  name.value = pageName();
  name.maxLength = 180;
  name.ariaLabel = tr("Nombre del marcador", "Bookmark name");
  const add = () => {
    if (current.add(name.value)) markPanel();
  };
  box.append(
    name,
    btn(tr("Añadir marcador", "Add bookmark"), add, "plus", "primary", true),
  );
  for (const m of p.marks) {
    const row = el("div", "pair");
    row.append(
      btn(m.label, () => navigate(m.at), "", "item"),
      btn(
        tr("Eliminar ", "Delete ") + m.label,
        () => {
          current.marks.splice(current.marks.indexOf(m), 1);
          current.save();
          markPanel();
        },
        "close",
      ),
    );
    box.append(row);
  }
  const pick = el("input");
  pick.type = "file";
  pick.accept = ".json";
  pick.hidden = true;
  const msg = el(
    "small",
    "muted",
    tr(
      "Solo se exportan los nombres y los destinos de los marcadores junto a la huella del archivo.",
      "Export includes bookmark labels, positions and the file fingerprint.",
    ),
  );
  pick.onchange = async () => {
    try {
      await current.import(pick.files![0]);
      if (p === current) markPanel();
    } catch {
      msg.textContent = tr(
        "Archivo de marcadores inválido o de otro documento.",
        "Invalid bookmarks or a different document.",
      );
      msg.className = "error";
    }
  };
  box.append(
    msg,
    pick,
    btn(tr("Importar", "Import"), () => pick.click(), "open", "item", true),
  );
  if (p.marks.length)
    box.append(
      btn(
        tr("Exportar marcadores", "Export bookmarks"),
        () => current.export(),
        "download",
        "item",
        true,
      ),
    );
}
function options() {
  if (!p) return;
  const current = p,
    box = show(tr("Opciones de lectura", "Reading options"), "side");
  function item(label: string, action: () => void, name: string) {
    box.append(
      btn(
        label,
        () => {
          panel.close();
          action();
        },
        name,
        "item",
        true,
      ),
    );
  }
  if (undo.length)
    item(tr("Volver", "Back"), () => historyMove(undo, redo), "back");
  if (redo.length)
    item(tr("Adelante", "Forward"), () => historyMove(redo, undo), "arrow");
  item(tr("Lectura inmersiva", "Immersive reading"), immersive, "hide");
  if (document.fullscreenEnabled)
    item(
      tr("Pantalla completa", "Full screen"),
      () =>
        document.fullscreenElement
          ? document.exitFullscreen()
          : document.documentElement
              .requestFullscreen()
              .catch(() => toast(tr("No disponible", "Unavailable"))),
      "full",
    );
  item(tr("Marcadores", "Bookmarks"), markPanel, "mark");
  item(tr("Abrir ejemplo · Umbra", "Open sample · Umbra"), sample, "open");
  item(
    tr("Descargar ejemplo", "Download sample"),
    () => download("Umbra.dint", example()),
    "download",
  );
  if (HOSTED && self !== top && share)
    item(
      tr("Abrir aparte", "Open separately"),
      () => window.open(location.href, "_blank", "noopener,noreferrer"),
      "link",
    );
  item(
    tr("Empezar desde el principio", "Start over"),
    () => navigate({ page: current.doc.pages[0].id }),
    "back",
  );
  box.append(
    el(
      "small",
      "muted",
      !p.persistent || !p.enabled
        ? tr("Solo durante esta sesión", "Session only")
        : tr(
            "Memoria automática en este navegador. Los campos escritos solo duran esta sesión.",
            "Progress saved here. Typed input is session only.",
          ),
    ),
  );
  if (p.enabled)
    item(
      tr("Olvidar y desactivar memoria", "Forget and disable memory"),
      () => {
        const confirm = show(
          tr(
            "¿Borrar progreso y marcadores locales?",
            "Erase progress and local bookmarks?",
          ),
        );
        confirm.append(
          btn(
            tr("Borrar de este navegador", "Erase in this browser"),
            () => {
              current.forget();
              panel.close();
            },
            "",
            "primary",
          ),
        );
      },
      "close",
    );
  else
    item(
      tr("Activar memoria", "Enable memory"),
      () => {
        current.enabled = true;
        current.save();
      },
      "check",
    );
}
const errors: Record<string, string> = {
  format: tr(
    "Se necesita un documento .dint v2.",
    "A .dint v2 file is required.",
  ),
  size: tr(
    "El archivo supera los límites admitidos.",
    "File size limit exceeded.",
  ),
  remote: tr(
    "No se pudo leer el enlace. Comprueba el acceso o descarga el documento y ábrelo aquí.",
    "Cannot read the link. Check access or download and open the document here.",
  ),
  local: tr(
    "El navegador no pudo leer el archivo. Comprueba que sigue disponible y vuelve a seleccionarlo.",
    "The browser could not read the file. Check that it is available and select it again.",
  ),
  cancel: tr("Apertura cancelada", "Cancelled"),
  invalid: tr(
    "El archivo está dañado o contiene datos incompatibles.",
    "Damaged or unsupported file.",
  ),
  engine: tr(
    "No se pudo iniciar el lector. Prueba otro navegador.",
    "Reader unavailable. Try another browser.",
  ),
};
let abort: AbortController | undefined;
function parse(buffer: ArrayBuffer, signal: AbortSignal) {
  return new Promise<Package>((resolve, reject) => {
    const url = URL.createObjectURL(
      new Blob([WORKER_SOURCE], { type: "text/javascript" }),
    );
    const worker = new Worker(url);
    const timer = setTimeout(() => fail("invalid"), 30000);
    function clean() {
      clearTimeout(timer);
      worker.terminate();
      URL.revokeObjectURL(url);
      signal.removeEventListener("abort", cancel);
    }
    function fail(message: string) {
      clean();
      reject(Error(message));
    }
    function cancel() {
      fail("cancel");
    }
    signal.addEventListener("abort", cancel);
    worker.onmessage = (e) => {
      clean();
      if (e.data.error) reject(Error(e.data.error));
      else resolve(e.data);
    };
    worker.onerror = () => fail("engine");
    worker.postMessage(buffer, [buffer]);
  });
}
async function fetchFile(url: string, signal: AbortSignal) {
  let response: Response;
  try {
    const u = new URL(url, location.href);
    if (
      (u.protocol !== "https:" && u.origin !== location.origin) ||
      u.username ||
      u.password
    )
      throw Error();
    response = await fetch(u, {
      signal,
      credentials: "omit",
      redirect: "error",
      referrerPolicy: "no-referrer",
      cache: "no-store",
    });
    if (!response.ok || !response.body) throw Error();
  } catch {
    throw Error("remote");
  }
  const reader = response.body.getReader(),
    chunks: BlobPart[] = [];
  let size = 0;
  for (;;) {
    const { done, value } = await reader.read();
    if (done) break;
    if ((size += value.length) > MAX) {
      await reader.cancel();
      throw Error("size");
    }
    chunks.push(value as Uint8Array<ArrayBuffer>);
  }
  return new Blob(chunks);
}
async function readBytes(blob: Blob, signal: AbortSignal) {
  try {
    return await blob.arrayBuffer();
  } catch (error) {
    // WebKit can lose access to a selected file during asynchronous reads.
    // Retry just the local I/O once, never a download or a failed validation.
    if (
      !(blob instanceof File) ||
      !(error instanceof DOMException) ||
      !["NotFoundError", "NotReadableError"].includes(error.name)
    )
      throw error;
    signal.throwIfAborted();
    return new Promise<ArrayBuffer>((resolve, reject) => {
      const reader = new FileReader();
      const stop = () => reader.abort();
      signal.addEventListener("abort", stop, { once: true });
      reader.onloadend = () => {
        signal.removeEventListener("abort", stop);
        if (reader.result instanceof ArrayBuffer) resolve(reader.result);
        else reject(Error("local"));
      };
      reader.readAsArrayBuffer(blob);
    });
  }
}
async function load(file: Blob | string) {
  abort?.abort();
  revoke();
  panel.close();
  const request = (abort = new AbortController()),
    signal = request.signal;
  const timeout = window.setTimeout(() => request.abort("timeout"), 60000);
  busy.hidden = false;
  busy.replaceChildren(
    el("span", "", tr("Abriendo documento…", "Opening document…")),
    btn(tr("Cancelar", "Cancel"), () => request.abort(), "close"),
  );
  try {
    const blob =
      typeof file === "string" ? await fetchFile(file, signal) : file;
    if (blob.size > MAX) throw Error("size");
    const bytes = await readBytes(blob, signal);
    signal.throwIfAborted();
    const pack = await parse(bytes, signal);
    signal.throwIfAborted();
    remember();
    const session = new Progress(
      pack.manifest,
      pack.hash,
      typeof file === "string",
    );
    render?.release();
    p = session;
    render = new Renderer(
      session,
      pack.resources,
      (page) => navigate({ page }),
      revoke,
    );
    share = typeof file === "string";
    undo.length = redo.length = 0;
    root.classList.remove("immersive");
    draw(p.at);
    if (!p.persistent) toast(tr("Solo durante esta sesión", "Session only"));
  } catch (err) {
    if (request !== abort) return;
    const message =
      errors[
        signal.aborted
          ? signal.reason === "timeout"
            ? "remote"
            : "cancel"
          : (err as Error).message
      ] || errors.invalid;
    if (!p) {
      main.replaceChildren(
        el("h1", "", "Dinter"),
        el("p", "error", message),
        btn(openLabel, () => fileInput(), "open", "primary", true),
        btn(tr("Explorar Umbra", "Explore Umbra"), sample),
      );
    } else toast(message);
  } finally {
    clearTimeout(timeout);
    if (request === abort) busy.hidden = true;
  }
}
const fileInput = () => file.click();
const example = () =>
  new Blob([Uint8Array.from(atob(EXAMPLE), (c) => c.charCodeAt(0))]);
function sample() {
  void load(example());
}
file.onchange = async () => {
  const selected = file.files?.[0];
  if (!selected) return;
  await load(selected);
  if (file.files?.[0] === selected) file.value = "";
};
addEventListener("dragover", (e) => {
  e.preventDefault();
  root.classList.add("drag");
});
addEventListener("dragleave", (e) => {
  if (!e.relatedTarget) root.classList.remove("drag");
});
addEventListener("drop", (e) => {
  e.preventDefault();
  root.classList.remove("drag");
  const f = e.dataTransfer?.files[0];
  if (f) void load(f);
});
main.addEventListener("click", (e) => {
  if (
    root.classList.contains("immersive") &&
    !(e.target as Element).closest(
      "a,input,label,select,textarea,video,audio,button,summary,table",
    ) &&
    !getSelection()?.toString()
  )
    immersive();
});
addEventListener("keydown", (e) => {
  if (!p || panel.open) return;
  if (e.key === "Escape" && root.classList.contains("immersive")) {
    immersive();
    hide.focus();
    return;
  }
  if ((e.target as Element)?.closest("input,textarea,select,video,audio"))
    return;
  if (e.altKey || e.shiftKey) return;
  if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "f") {
    e.preventDefault();
    searchPanel();
  }
  if (e.ctrlKey || e.metaKey) return;
  if (e.key === "ArrowLeft") step(-1);
  if (e.key === "ArrowRight") step(1);
});
update();
const url = HOSTED
  ? new URLSearchParams(location.hash.slice(1)).get("src")
  : null;
if (url) void load(url);
else sample();
