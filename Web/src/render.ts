import { Block, Link, Page, Style } from "./model";
import { Progress } from "./progress";
import { el, btn, external, tr } from "./ui";
import { Tables, chart } from "./tables";
function style(node: HTMLElement, s: Style) {
  const c = node.style;
  if (s.background) c.backgroundColor = s.background;
  if (s.foreground) c.color = s.foreground;
  if (s.radius !== undefined) {
    c.borderRadius = s.radius + "px";
    node.style.setProperty("--radius", s.radius + "px");
  }
  if (s.borderWidth != null)
    c.border = s.borderWidth + "px solid " + (s.borderColor ?? "currentColor");
  if (s.tableHeaderBackground) c.setProperty("--head", s.tableHeaderBackground);
  if (s.fontSize)
    c.fontSize =
      s.fontSize > 26
        ? "clamp(22px,6vw," + s.fontSize + "px)"
        : s.fontSize + "px";
  if (s.fontFamily && /^[\p{L}\d _-]+$/u.test(s.fontFamily))
    c.fontFamily = s.fontFamily;
  if (s.fontWeight) c.fontWeight = String(s.fontWeight);
  if (s.italic !== undefined) c.fontStyle = s.italic ? "italic" : "normal";
  if (s.alignment) c.textAlign = s.alignment;
  if (s.padding) c.padding = s.padding.join("px ") + "px";
  if (s.margin) c.margin = s.margin.join("px ") + "px";
  if (s.maxWidth) c.maxWidth = s.maxWidth + "px";
}
export class Renderer {
  tables: Tables;
  urls = new Map<string, string>();
  layouts: ResizeObserver;
  constructor(
    readonly p: Progress,
    readonly resources: Map<string, Blob>,
    readonly go: (page: string) => void,
    readonly changed: () => void,
  ) {
    this.tables = new Tables(p);
    this.layouts = new ResizeObserver((entries) => {
      for (const item of entries) {
        const node = item.target as HTMLElement;
        const gap = Number(node.dataset.gap),
          min = Number(node.dataset.minimum);
        const n = Math.max(
          1,
          Math.min(
            Number(node.dataset.columns) || 12,
            node.children.length,
            Math.floor((item.contentRect.width + gap) / (min + gap)),
          ),
        );
        if (node.dataset.count !== String(n)) {
          node.dataset.count = String(n);
          requestAnimationFrame(() => {
            if (node.isConnected)
              node.style.gridTemplateColumns =
                "repeat(" + n + ",minmax(0,1fr))";
          });
        }
      }
    });
  }
  url(key: string) {
    if (!this.urls.has(key))
      this.urls.set(key, URL.createObjectURL(this.resources.get(key)!));
    return this.urls.get(key)!;
  }
  release() {
    this.layouts.disconnect();
    this.tables.refreshers.clear();
    for (const url of this.urls.values()) URL.revokeObjectURL(url);
    this.urls.clear();
  }
  page(page: Page) {
    this.release();
    const article = el("article");
    style(article, { ...this.p.doc.theme?.page, ...page.style });
    if (!page.hideTitle) article.append(el("h1", "", page.title));
    page.blocks.forEach((b, i) =>
      article.append(this.block(b, page.id + "." + i)),
    );
    this.tables.refresh();
    return article;
  }
  group(node: HTMLElement, b: Block, path: string, s: Style) {
    const body = el("div", "grid");
    const layout = s.layout;
    if (layout) {
      const gap = layout.gap ?? 14;
      body.style.gap = gap + "px";
      body.dataset.columns = String(layout.columns ?? 1);
      body.dataset.minimum = String(layout.minimumWidth || 180);
      body.dataset.gap = String(gap);
      this.layouts.observe(body);
    }
    const blocks = b.blocks!.map((child, i) =>
      this.block(child, path + "." + i),
    );
    body.append(...(layout?.reverse ? blocks.reverse() : blocks));
    node.append(body);
  }
  block(b: Block, k: string): HTMLElement {
    const p = this.p,
      kind = b.type,
      box = el(kind === "section" ? "details" : "div", "block " + kind);
    box.dataset.path = k;
    box.tabIndex = -1;
    const theme = p.doc.theme;
    const s = {
      ...(kind === "group" || kind === "text" ? theme?.[kind] : {}),
      ...b.style,
    };
    style(box, s);
    const link = (l: Link) => () =>
      l.page ? this.go(l.page) : external(l.url!);
    if (
      b.title &&
      ![
        "tabs",
        "section",
        "selector",
        "link",
        "input",
        "video",
        "audio",
      ].includes(kind)
    )
      box.append(el(kind === "metric" ? "small" : "h2", "", b.title));
    switch (kind) {
      case "text": {
        const t = el("div", "copy");
        if (!b.spans) t.textContent = b.text!;
        else
          for (const sp of b.spans) {
            const n =
              sp.page || sp.url
                ? btn(sp.text, link(sp), "", "inline")
                : el(sp.code ? "code" : "span", "", sp.text);
            if (sp.bold) n.style.fontWeight = "bold";
            if (sp.italic) n.style.fontStyle = "italic";
            if (sp.highlight) n.classList.add("highlight");
            t.append(n);
          }
        box.append(t);
        break;
      }
      case "section": {
        const d = box as HTMLDetailsElement;
        d.open = p.opened.has(k);
        d.append(el("summary", "", b.title));
        d.ontoggle = () => {
          if (d.isConnected) {
            if (d.open) p.opened.add(k);
            else p.opened.delete(k);
          }
        };
        this.group(box, b, k, s);
        break;
      }
      case "group":
        this.group(box, b, k, s);
        break;
      case "tabs": {
        if (b.title) box.append(el("h2", "", b.title));
        const list = el("div", "tabbar");
        list.role = "group";
        list.setAttribute("aria-label", b.title ?? tr("Pestañas", "Tabs"));
        box.append(list);
        const panes = b.blocks!.map((child, i) =>
          this.block({ ...child, title: undefined }, k + "." + i),
        );
        const pick = (n: number) => {
          p.tabs.set(k, n);
          panes.forEach((pane, i) => {
            pane.hidden = i !== n;
            list.children[i].setAttribute("aria-pressed", String(n === i));
          });
        };
        b.blocks!.forEach((child, i) =>
          list.append(btn(child.title!, () => pick(i))),
        );
        box.append(...panes);
        pick(p.tabs.get(k) ?? b.default ?? 0);
        break;
      }
      case "link":
        box.append(
          btn(b.title!, link(b), b.page ? "arrow" : "link", "primary", true),
        );
        break;
      case "image": {
        const image = el("img");
        image.alt = b.text!;
        image.src = this.url(b.resource!);
        image.loading = "lazy";
        image.onerror = () =>
          image.replaceWith(
            el("p", "error", tr("Imagen no disponible", "Image unavailable")),
          );
        box.append(image, el("small", "caption", b.text));
        break;
      }
      case "audio":
      case "video": {
        box.append(el("h2", "", b.title));
        if (b.resource) {
          const media = el(kind);
          media.controls = true;
          media.preload = "metadata";
          media.setAttribute("aria-label", b.title!);
          if (kind === "video") media.setAttribute("playsinline", "");
          media.onerror = () => {
            if (media.isConnected) {
              const a = el(
                "a",
                "",
                tr("Guardar archivo multimedia", "Save media"),
              );
              a.download = b.resource!.split("/").pop()!;
              a.href = media.src;
              media.replaceWith(
                el(
                  "p",
                  "error",
                  tr(
                    "Este navegador no puede reproducir el archivo.",
                    "Playback unavailable in this browser.",
                  ),
                ),
                a,
              );
            }
          };
          media.src = this.url(b.resource);
          box.append(media);
        } else
          box.append(
            btn(
              tr(
                "Vídeo externo · requiere conexión",
                "External video · online only",
              ),
              link(b),
              "link",
              "",
              true,
            ),
          );
        if (b.text) box.append(el("p", "", b.text));
        break;
      }
      case "progress": {
        const bar = el("progress");
        bar.max = b.maximum! - b.minimum!;
        if (b.value !== undefined) bar.value = b.value - b.minimum!;
        bar.setAttribute("aria-label", b.title!);
        box.append(bar);
        break;
      }
      case "selector": {
        const label = el("label", "", b.title),
          choice = el("select");
        for (const option of b.options!)
          choice.append(el("option", "", option.label));
        choice.selectedIndex = p.choices.get(b.id!) ?? b.default ?? 0;
        choice.onchange = () => {
          this.changed();
          p.choices.set(b.id!, choice.selectedIndex);
          this.tables.refresh(true);
        };
        label.append(choice);
        box.append(label);
        break;
      }
      case "input": {
        const label = el("label", "", b.title),
          id = b.id!,
          type = b.inputKind!;
        const field = type === "multiline" ? el("textarea") : el("input");
        const toggle = type === "switch" || type === "checkbox";
        const initial =
          p.inputs.get(id) ??
          b.initial ??
          (type === "range" ? String(b.minimum) : "");
        if (field instanceof HTMLInputElement) {
          field.type = toggle ? "checkbox" : type;
          if (type === "switch") field.role = "switch";
          if (toggle) field.checked = initial === "true";
          if (type === "range") {
            field.min = String(b.minimum);
            field.max = String(b.maximum);
          }
          if (type === "number" || type === "range") field.step = "any";
        }
        field.autocomplete = "off";
        field.placeholder = b.placeholder ?? "";
        field.value = initial;
        if (b.resource) {
          const img = el("img", "mini");
          img.alt = "";
          img.src = this.url(b.resource);
          label.prepend(img);
        }
        label.append(field);
        box.append(label);
        const value = () =>
          toggle ? String((field as HTMLInputElement).checked) : field.value;
        const out = el("output", "", value());
        if (type === "range") box.append(out);
        p.inputs.set(id, value());
        const edit = () => {
          this.changed();
          out.value = value();
          p.inputs.set(id, value());
          this.tables.refresh(true);
        };
        field.oninput = edit;
        if (b.clearable && !toggle && type !== "range")
          box.append(
            btn(tr("Borrar", "Clear"), () => {
              field.value = "";
              edit();
              field.focus();
            }),
          );
        if (b.text) box.append(el("small", "", b.text));
        break;
      }
      case "table":
        this.tables.render(b, box);
        break;
      case "metric":
        box.append(this.tables.metric(b));
        break;
      case "chart":
        box.append(chart(b, p.doc.data![b.dataset!]!));
        break;
    }
    return box;
  }
}
