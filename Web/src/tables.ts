import Decimal from "decimal.js";
import { Block, DataSet, Field, Scalar, fold } from "./model";
import { Progress } from "./progress";
import { btn, el, show, tr, toast } from "./ui";
Decimal.set({ precision: 64 });
export function display(f: Field, v: Scalar | undefined) {
  if (v == null) return "—";
  if (typeof v === "boolean") return v ? tr("Sí", "Yes") : tr("No", "No");
  const parts = f.type === "number" ? new Decimal(v).toFixed().split(".") : [];
  return (
    (f.type === "number"
      ? parts[0].replace(/\B(?=(\d{3})+(?!\d))/g, ".") +
        (parts[1] ? "," + parts[1] : "")
      : v) + (f.unit ? " " + f.unit : "")
  );
}
export function chart(b: Block, ds: DataSet) {
  const box = el("div", "bars"),
    c = b.chart!;
  const field = ds.fields.find((f) => f.id === c.value)!;
  const rows = ds.rows.slice(0, c.limit ?? 12);
  const values = rows.map((r) => Number(r[c.value] ?? 0));
  const min = Math.min(0, ...values),
    max = Math.max(0, ...values),
    scale = 100 / (max - min || 1);
  rows.forEach((row, i) => {
    const line = el("div", "barline"),
      track = el("div", "track"),
      bar = el("div", "bar");
    bar.style.marginLeft = (Math.min(0, values[i]) - min) * scale + "%";
    bar.style.width = Math.abs(values[i]) * scale + "%";
    bar.style.background =
      values[i] < 0
        ? (c.negativeColor ?? "#c0523d")
        : (c.positiveColor ?? "#00756c");
    track.append(bar);
    line.append(
      el("span", "", String(row[c.category] ?? i + 1)),
      track,
      el("b", "", display(field, row[c.value])),
    );
    box.append(line);
  });
  if (!rows.length) box.append(el("p", "", tr("Sin datos", "No data")));
  if (ds.rows.length > rows.length)
    box.append(
      el(
        "small",
        "",
        tr("Filas omitidas", "Rows omitted") +
          " · " +
          (ds.rows.length - rows.length),
      ),
    );
  return box;
}
export const limit = 12;
export class Tables {
  readonly refreshers = new Set<() => void>();
  constructor(readonly p: Progress) {}
  refresh(reset = false) {
    if (reset) for (const t of this.p.tables.values()) t.page = 0;
    this.refreshers.forEach((f) => f());
    this.p.save();
  }
  visible(b: Block) {
    const id = b.id!,
      p = this.p,
      ds = p.doc.data![b.dataset!],
      state = p.table(id);
    const query = fold(p.queries.get(id) ?? "");
    const filters = (b.filters ?? []).map((f) => {
      const src = p.byId(f.selector)!;
      let value: Scalar;
      if (src.type === "selector")
        value = src.options![p.choices.get(src.id!) ?? src.default ?? 0].value;
      else {
        const s =
          p.inputs.get(src.id!) ??
          src.initial ??
          (src.inputKind === "range" ? String(src.minimum) : "");
        value = ["checkbox", "switch"].includes(src.inputKind!)
          ? s === "true"
          : s || null;
      }
      return {
        field: f.field,
        numeric: ds.fields.find((k) => k.id === f.field)!.type === "number",
        value,
      };
    });
    const rows = ds.rows
      .map((r, i) => i)
      .filter((i) => {
        const row = ds.rows[i];
        return (
          filters.every(
            ({ field, numeric, value }) =>
              value === null ||
              (numeric
                ? row[field] != null &&
                  new Decimal(String(row[field])).eq(String(value))
                : row[field] === value),
          ) &&
          (!query ||
            ds.fields.some((f) => fold(display(f, row[f.id])).includes(query)))
        );
      });
    const sort = ds.fields.find((f) => f.id === state.sort);
    if (sort)
      rows.sort((i, j) => {
        const a = ds.rows[i][sort.id],
          b = ds.rows[j][sort.id];
        if (a == null || b == null)
          return Number(a == null) - Number(b == null);
        return (
          (state.desc ? -1 : 1) *
          (sort.type === "number"
            ? new Decimal(String(a)).cmp(String(b))
            : String(a).localeCompare(String(b), "es"))
        );
      });
    return rows;
  }
  metric(b: Block) {
    const node = el("strong", "metric"),
      table = this.p.byId(b.table!)!,
      ds = this.p.doc.data![table.dataset!];
    this.refreshers.add(() => {
      const visible = this.visible(table);
      if (b.operation === "count") {
        node.textContent = String(visible.length);
        return;
      }
      const f = ds.fields.find((k) => k.id === b.field)!;
      const values = visible
        .map((i) => ds.rows[i][f.id])
        .filter((v) => v != null)
        .map((v) => new Decimal(String(v)));
      if (!values.length) {
        node.textContent = "—";
        return;
      }
      let total = values.reduce((a, v) =>
        b.operation === "min"
          ? Decimal.min(a, v)
          : b.operation === "max"
            ? Decimal.max(a, v)
            : a.add(v),
      );
      if (b.operation === "average")
        total = total.div(values.length).toDecimalPlaces(8);
      node.textContent = display(f, total.toFixed());
    });
    return node;
  }
  render(b: Block, box: HTMLElement) {
    const p = this.p,
      id = b.id!,
      state = p.table(id),
      ds = p.doc.data![b.dataset!];
    const fields = (ids?: string[]) =>
      ids ? ids.map((i) => ds.fields.find((f) => f.id === i)!) : ds.fields;
    const cols = fields(b.columns);
    const controls = el("div", "controls"),
      area = el("div", "scroll"),
      pager = el("div", "controls");
    if (b.search) {
      const q = el("input");
      q.type = "search";
      q.placeholder = tr("Buscar en la tabla", "Search table");
      q.setAttribute("aria-label", q.placeholder);
      q.value = p.queries.get(id) ?? "";
      q.oninput = () => {
        p.queries.set(id, q.value);
        state.page = 0;
        this.refresh();
      };
      controls.append(q);
    }
    function detail(indexes: number[]) {
      const content = show(
        indexes.length === 1
          ? tr("Detalle", "Details")
          : tr("Comparación", "Comparison"),
        "wide",
      );
      const scroll = el("div", "scroll"),
        table = el("table", "compare");
      const head = table.createTHead().insertRow(),
        body = table.createTBody();
      head.append(el("th", "", b.title));
      for (const i of indexes)
        head.append(el("th", "", display(cols[0], ds.rows[i][cols[0].id])));
      for (const f of fields(b.details)) {
        const line = body.insertRow();
        line.append(el("th", "", f.label));
        for (const i of indexes)
          line.insertCell().textContent = display(f, ds.rows[i][f.id]);
      }
      scroll.append(table);
      content.append(scroll);
    }
    const compare = btn(
      tr("Comparar", "Compare"),
      () => detail(state.selected),
      "",
      "primary",
    );
    const count = el("span", "muted");
    count.role = "status";
    controls.append(count);
    if (b.compare) controls.append(compare);
    box.append(controls, area, pager);
    const update = () => {
      compare.disabled = state.selected.length < 2;
      compare.textContent =
        tr("Comparar", "Compare") + " · " + state.selected.length;
    };
    this.refreshers.add(() => {
      const rows = this.visible(b),
        pages = Math.ceil(rows.length / limit);
      state.page = Math.max(0, Math.min(state.page, pages - 1));
      count.textContent = rows.length + " / " + ds.rows.length;
      update();
      const table = el("table");
      table.setAttribute("aria-label", b.title!);
      const head = table.createTHead().insertRow();
      if (b.compare) head.append(el("th", "", tr("Elegir", "Select")));
      for (const f of cols) {
        const th = el("th");
        if (b.sort) {
          const active = state.sort === f.id;
          th.setAttribute(
            "aria-sort",
            active ? (state.desc ? "descending" : "ascending") : "none",
          );
          const sort = btn(
            f.label + (!active ? " ↕" : state.desc ? " ↓" : " ↑"),
            () => {
              if (!active) {
                state.sort = f.id;
                state.desc = false;
              } else if (!state.desc) state.desc = true;
              else state.sort = undefined;
              state.page = 0;
              this.refresh();
              area.querySelectorAll("button")[cols.indexOf(f)]?.focus();
            },
          );
          th.append(sort);
        } else th.textContent = f.label;
        head.append(th);
      }
      head.append(el("th", "", tr("Ficha", "Details")));
      const body = table.createTBody();
      for (const i of rows.slice(
        state.page * limit,
        (state.page + 1) * limit,
      )) {
        const row = body.insertRow(),
          data = ds.rows[i],
          name = display(cols[0], data[cols[0].id]);
        row.dataset.row = String(i);
        row.tabIndex = -1;
        if (b.compare) {
          const check = el("input");
          check.type = "checkbox";
          check.checked = state.selected.includes(i);
          check.setAttribute("aria-label", tr("Elegir ", "Select ") + name);
          check.onchange = () => {
            if (check.checked && state.selected.length >= 50) {
              check.checked = false;
              toast(tr("Máximo de 50 filas", "Maximum 50 rows"));
              return;
            }
            state.selected = check.checked
              ? [...state.selected, i]
              : state.selected.filter((k) => k !== i);
            update();
            p.save();
          };
          row.insertCell().append(check);
        }
        for (const f of cols)
          row.insertCell().textContent = display(f, data[f.id]);
        row
          .insertCell()
          .append(
            btn(
              tr("Detalle de ", "Details for ") + name,
              () => detail([i]),
              "next",
            ),
          );
      }
      area.replaceChildren(
        rows.length
          ? table
          : el("p", "", tr("Sin coincidencias", "No results")),
      );
      pager.replaceChildren();
      if (pages > 1) {
        const back = btn(
          tr("Filas anteriores", "Previous rows"),
          () => {
            state.page--;
            this.refresh();
          },
          "prev",
        );
        const next = btn(
          tr("Filas siguientes", "Next rows"),
          () => {
            state.page++;
            this.refresh();
          },
          "next",
        );
        back.disabled = !state.page;
        next.disabled = state.page === pages - 1;
        pager.append(
          back,
          el("span", "", state.page + 1 + " / " + pages),
          next,
        );
      }
    });
  }
}
