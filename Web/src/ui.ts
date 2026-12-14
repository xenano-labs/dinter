export const en = navigator.language.startsWith("en");
export const tr = (es: string, english: string) => (en ? english : es);
export function el<K extends keyof HTMLElementTagNameMap>(
  tag: K,
  cls = "",
  text?: string,
) {
  const node = document.createElement(tag);
  node.className = cls;
  if (text !== undefined) node.textContent = text;
  return node;
}
const icons: Record<string, string> = {
  index: "M4 5h16M4 12h16M4 19h16",
  search: "M18 10a7.5 7.5 0 1 1-15 0 7.5 7.5 0 0 1 15 0M16 16l5 5",
  mark: "M6 4q0-1 1-1h10q1 0 1 1v17l-6-4-6 4Z",
  close: "M6 6l12 12M6 18L18 6",
  next: "M9 5l7 7-7 7",
  prev: "M15 5l-7 7 7 7",
  more: "M5 11a1 1 0 1 1 0 2 1 1 0 1 1 0-2m7 0a1 1 0 1 1 0 2 1 1 0 1 1 0-2m7 0a1 1 0 1 1 0 2 1 1 0 1 1 0-2",
  open: "M3 19V5h7l2 3h8v3M3 19l3-8h16l-3 8Z",
  full: "M4 9V4h5M15 4h5v5M20 15v5h-5M9 20H4v-5",
  hide: "M4 4h16v16H4ZM4 9h16M10 15l2-2 2 2",
  back: "M20 12H4m7-7-7 7 7 7",
  arrow: "M4 12h16m-7-7 7 7-7 7",
  download: "M12 3v12m-5-5 5 5 5-5M4 16v4h16v-4",
  check: "M4 12l5 5L20 6",
  link: "M7 17 18 6M8 6h10v10",
  plus: "M4 12h16M12 4v16",
};
export function icon(name: string) {
  const svg = document.createElementNS("http://www.w3.org/2000/svg", "svg");
  svg.setAttribute("viewBox", "0 0 24 24");
  svg.setAttribute("aria-hidden", "true");
  const path = document.createElementNS(svg.namespaceURI, "path");
  path.setAttribute("d", icons[name]);
  svg.append(path);
  return svg;
}
export function btn(
  label: string,
  action: () => void,
  name = "",
  cls = "",
  visible = !name,
) {
  const b = el("button", cls);
  b.type = "button";
  b.onclick = action;
  b.title = label;
  b.setAttribute("aria-label", label);
  if (name) b.append(icon(name));
  if (visible) b.append(el("span", "", label));
  return b;
}
export function download(name: string, data: Blob) {
  const a = el("a");
  a.href = URL.createObjectURL(data);
  a.download = name;
  a.click();
  setTimeout(() => URL.revokeObjectURL(a.href), 30000);
}
export const panel = el("dialog"),
  notice = el("div", "notice");
notice.role = "status";
notice.hidden = true;
let timer = 0;
export function toast(text: string) {
  notice.textContent = text;
  notice.hidden = false;
  clearTimeout(timer);
  timer = window.setTimeout(() => (notice.hidden = true), 4500);
}
export function show(title: string, cls = "") {
  if (panel.open) panel.close();
  const h = el("h2", "", title);
  h.id = "heading";
  const header = el("header");
  header.append(
    h,
    btn(tr("Cerrar", "Close"), () => panel.close(), "close"),
  );
  panel.setAttribute("aria-labelledby", "heading");
  panel.className = cls;
  const content = el("div", "content");
  panel.replaceChildren(header, content);
  panel.showModal();
  return content;
}
panel.addEventListener("close", () => {
  if (!panel.open) panel.replaceChildren();
});
panel.onclick = (e) => {
  if (e.target === panel) {
    const r = panel.getBoundingClientRect();
    if (
      e.clientX < r.left ||
      e.clientX > r.right ||
      e.clientY < r.top ||
      e.clientY > r.bottom
    )
      panel.close();
  }
};
export function external(url: string) {
  const box = show(tr("Abrir enlace externo", "Open external link"));
  box.append(el("p", "", url));
  const a = el(
    "a",
    "primary",
    tr("Continuar en el navegador", "Continue in browser"),
  );
  a.rel = "noopener noreferrer";
  a.target = "_blank";
  a.href = url;
  a.onclick = () => panel.close();
  box.append(a);
}
