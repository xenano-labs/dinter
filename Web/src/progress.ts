import { Block, Manifest, walk } from "./model";
import { download, tr, toast } from "./ui";
export type Point = { page: string; path?: string; offset?: number };
type Mark = { label: string; at: Point };
export type TableState = {
  sort?: string;
  desc?: boolean;
  selected: number[];
  page: number;
};
export class Progress {
  readonly key: string;
  readonly paths = new Map<string, Block>();
  readonly ids = new Map<string, string>();
  readonly inputs = new Map<string, string>();
  readonly queries = new Map<string, string>();
  choices = new Map<string, number>();
  tables = new Map<string, TableState>();
  tabs = new Map<string, number>();
  opened = new Set<string>();
  marks: Mark[] = [];
  at: Point;
  enabled = true;
  persistent = true;
  constructor(
    readonly doc: Manifest,
    readonly hash: string,
    hostedFile = false,
  ) {
    this.key =
      "dinter.read.1." +
      (self === top ? "local." : hostedFile ? "embed.link." : "embed.local.") +
      hash;
    this.at = { page: doc.pages[0].id };
    for (const source of Object.values(doc.data ?? {}))
      for (const row of source.rows) Object.setPrototypeOf(row, null);
    for (const page of doc.pages)
      walk(
        page.blocks,
        (b, k) => {
          this.paths.set(k, b);
          if (b.id) this.ids.set(b.id, k);
        },
        page.id,
      );
    try {
      const raw = localStorage.getItem(this.key);
      if (!raw) return;
      const x = JSON.parse(raw);
      if (x.disabled) {
        this.enabled = false;
        return;
      }
      if (this.valid(x.at))
        this.at = { page: x.at.page, path: x.at.path, offset: x.at.offset };
      this.marks = this.validate(x.marks);
      for (const [id, index] of x.choices) {
        const b = this.byId(id);
        if (Number.isInteger(index) && b?.options?.[index])
          this.choices.set(id, index);
      }
      for (const [id, t] of x.tables) {
        const b = this.byId(id);
        if (b?.type !== "table") continue;
        const ds = doc.data![b.dataset!];
        if (
          Array.isArray(t.selected) &&
          t.selected.length <= 50 &&
          t.selected.every((n: number) => Number.isInteger(n) && ds.rows[n])
        ) {
          this.tables.set(id, {
            selected: t.selected,
            page: Number.isSafeInteger(t.page) && t.page >= 0 ? t.page : 0,
            sort: ds.fields.some((f) => f.id === t.sort) ? t.sort : undefined,
            desc: !!t.desc,
          });
        }
      }
    } catch {
      this.persistent = false;
    }
  }
  byId(id: string) {
    return this.paths.get(this.ids.get(id)!);
  }
  valid(p: Point) {
    return (
      p &&
      this.doc.pages.some((v) => v.id === p.page) &&
      (p.path === undefined ||
        (typeof p.path === "string" &&
          p.path.startsWith(p.page + ".") &&
          this.paths.has(p.path))) &&
      (p.offset === undefined ||
        (Number.isFinite(p.offset) && p.offset >= 0 && p.offset <= 1))
    );
  }
  private validate(marks: Mark[]) {
    if (
      !Array.isArray(marks) ||
      marks.length > 500 ||
      !marks.every(
        (m) =>
          m &&
          typeof m.label === "string" &&
          m.label.length <= 180 &&
          this.valid(m.at),
      )
    )
      throw Error();
    return marks.map(({ label, at }) => ({
      label,
      at: { page: at.page, path: at.path, offset: at.offset },
    }));
  }
  table(id: string) {
    if (!this.tables.has(id)) this.tables.set(id, { selected: [], page: 0 });
    return this.tables.get(id)!;
  }
  save() {
    if (!this.enabled) return;
    try {
      localStorage.setItem(
        this.key,
        JSON.stringify({
          marks: this.marks,
          at: this.at,
          choices: [...this.choices],
          tables: [...this.tables],
        }),
      );
      this.persistent = true;
    } catch {
      if (this.persistent)
        toast(tr("Solo durante esta sesión", "Session only"));
      this.persistent = false;
    }
  }
  forget() {
    this.enabled = false;
    this.marks = [];
    try {
      localStorage.removeItem(this.key);
      localStorage.setItem(this.key, '{"disabled":true}');
    } catch {
      this.persistent = false;
    }
  }
  add(label: string) {
    if (!label.trim() || this.marks.length >= 500) return false;
    this.marks.push({ label: label.trim().slice(0, 180), at: { ...this.at } });
    this.save();
    return true;
  }
  export() {
    const data = { version: 1, sha256: this.hash, marks: this.marks };
    download(
      "Dinter-" + this.hash.slice(0, 10) + ".json",
      new Blob([JSON.stringify(data, null, 2)], { type: "application/json" }),
    );
  }
  async import(file: File) {
    if (file.size > 2 * 1024 * 1024) throw Error();
    const x = JSON.parse(await file.text());
    if (x.version !== 1 || x.sha256 !== this.hash) throw Error();
    const merged = new Map<string, Mark>();
    for (const m of this.validate(this.marks).concat(this.validate(x.marks)))
      merged.set(JSON.stringify(m), m);
    if (merged.size > 500) throw Error();
    this.marks = [...merged.values()];
    this.save();
  }
}
