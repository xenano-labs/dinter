import { Progress } from "./progress";
import { btn, el, tr } from "./ui";
// Only hosted, explicitly configured frames may receive requests. Local files stay private.
export function bridge(
  session: () => Progress | undefined,
  go: (page: string) => void,
) {
  let pending: { id: string; end: (approved?: boolean) => void } | undefined;
  const cancel = () => pending?.end();
  if (!HOSTED || parent === self || parent !== top) return cancel;
  const seen = new Set<string>();
  window.addEventListener("pagehide", cancel);
  window.addEventListener("message", (e) => {
    const m = e.data;
    if (
      e.source !== parent ||
      e.origin === location.origin ||
      !ALLOWED_PARENTS.includes(e.origin) ||
      m?.protocol !== "dinter/1" ||
      typeof m.id !== "string" ||
      !/^[\w-]{1,80}$/.test(m.id) ||
      seen.has(m.id) ||
      seen.size >= 10000
    )
      return;
    seen.add(m.id);
    const p = session();
    const send = (status: string, values?: unknown) =>
      parent.postMessage(
        { protocol: "dinter/1", id: m.id, status, values },
        e.origin,
      );
    if (m.command === "cancel") {
      if (pending?.id === m.requestId) cancel();
      send("cancelled");
      return;
    }
    if (!p) {
      send("unavailable");
      return;
    }
    if (m.command === "ready") {
      send("ready");
      return;
    }
    if (m.command === "goTo") {
      if (p.doc.pages.some((v) => v.id === m.page)) {
        cancel();
        go(m.page);
        send("ok");
      } else send("invalid");
      return;
    }
    if (
      m.command !== "requestShare" ||
      pending ||
      !Array.isArray(m.fields) ||
      !m.fields.length ||
      m.fields.length > 20 ||
      new Set(m.fields).size !== m.fields.length
    ) {
      send("invalid");
      return;
    }
    const items: { id: string; title: string; value: string }[] = [];
    for (const id of m.fields) {
      if (typeof id !== "string") {
        send("invalid");
        return;
      }
      const b = p.byId(id);
      if (!b || !["selector", "input"].includes(b.type)) {
        send("invalid");
        return;
      }
      const value =
        b.type === "selector"
          ? b.options![p.choices.get(id) ?? b.default ?? 0].label
          : (p.inputs.get(id) ?? "");
      items.push({ id, title: b.title!, value });
    }
    const bar = el("aside", "request");
    let popup: Window | null = null;
    const stop = window.setTimeout(() => end(), 60000);
    const watch = window.setInterval(() => {
      if (popup?.closed) end();
    }, 500);
    function end(approved = false) {
      if (pending?.id !== m.id) return;
      pending = undefined;
      clearTimeout(stop);
      clearInterval(watch);
      bar.remove();
      popup?.close();
      window.removeEventListener("message", confirmation);
      if (approved && p === session())
        send("approved", Object.fromEntries(items.map((x) => [x.id, x.value])));
      else send("denied");
    }
    function confirmation(r: MessageEvent) {
      if (!popup || r.source !== popup || r.origin !== location.origin) return;
      if (r.data === "confirm-ready")
        popup.postMessage({ items, destination: e.origin }, location.origin);
      if (r.data === "allow" || r.data === "deny") end(r.data === "allow");
    }
    pending = { id: m.id, end };
    bar.append(
      el(
        "span",
        "",
        e.origin + tr(" solicita respuestas", " requests answers"),
      ),
      btn(
        tr("Revisar", "Review"),
        () => {
          if (popup && !popup.closed) {
            popup.focus();
            return;
          }
          window.addEventListener("message", confirmation);
          popup = window.open(
            "./consent.html",
            "_blank",
            "popup,width=540,height=620",
          );
          if (!popup) end();
        },
        "",
        "primary",
      ),
      btn(tr("Rechazar", "Deny"), () => end()),
    );
    document.body.append(bar);
  });
  return cancel;
}
