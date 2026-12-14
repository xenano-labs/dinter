// Public ES module. Bind to a specific hosted viewer and never use a wildcard origin.
export function connect(frame: HTMLIFrameElement) {
  const origin = new URL(frame.src).origin;
  const waiting = new Map<string, (r: Record<string, unknown>) => void>();
  if (origin === "null" || origin === location.origin)
    throw Error("Use an isolated viewer origin");
  function receive(e: MessageEvent) {
    if (
      e.origin !== origin ||
      e.source !== frame.contentWindow ||
      e.data?.protocol !== "dinter/1"
    )
      return;
    waiting.get(e.data.id)?.(e.data);
  }
  window.addEventListener("message", receive);
  function request(command: string, payload: object = {}) {
    const id = crypto.randomUUID();
    const response = new Promise<Record<string, unknown>>((resolve) => {
      const timer = setTimeout(() => {
        waiting.delete(id);
        resolve({ status: "timeout" });
      }, 65000);
      waiting.set(id, (result) => {
        clearTimeout(timer);
        waiting.delete(id);
        resolve(result);
      });
      frame.contentWindow?.postMessage(
        { protocol: "dinter/1", id, command, ...payload },
        origin,
      );
    });
    return Object.assign(response, { id });
  }
  return {
    ready: () => request("ready"),
    goTo: (page: string) => request("goTo", { page }),
    requestShare: (fields: string[]) => request("requestShare", { fields }),
    cancel: (requestId: string) => request("cancel", { requestId }),
    dispose() {
      window.removeEventListener("message", receive);
      for (const cb of waiting.values()) cb({ status: "disposed" });
    },
  };
}
