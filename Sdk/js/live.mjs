// SPDX-License-Identifier: MPL-2.0
// The schema checks shapes and arities. Resolve references, types and units
// without executing formulas or loading any external data.
const hasText = value => /[^\u0009-\u000D\u0020\u0085\u00A0\u1680\u2000-\u200A\u2028\u2029\u202F\u205F\u3000]/u.test(value);

export function checkLive(manifest, blocks, pages, require, inputType, integral) {
  const { live } = manifest;
  const datasets = new Map(Object.entries(manifest.data ?? {}));
  const fields = new Map([...datasets].map(([id, data]) => [id, new Map(data.fields.map(f => [f.id, f]))]));
  const rules = new Map(Object.entries(live.rules ?? {}));
  const tables = new Map(Object.entries(live.datasets ?? {}));
  const bindings = new Map(Object.entries(live.bindings ?? {}));
  const compiled = new Map(), active = new Set(), choices = new Map(), keys = new Map();
  let cost = 0, nodes = 0;
  function charge(work) {
    cost += work;
    require(cost <= 1_000_000, 'Live operation budget exceeded');
  }
  function field(dataset, id) {
    const f = fields.get(dataset)?.get(id);
    require(f, 'Unknown field: ' + id);
    return f;
  }
  function computed(dataset, id) {
    return Object.hasOwn(tables.get(dataset)?.columns ?? {}, id);
  }
  const literal = x => typeof x === 'string' ? 'text' : typeof x;
  const expect = (node, type) => require(node.type === 'missing' || node.type === type, 'Expected ' + type);
  const leaf = (type, unit) => ({ type, unit, work: 1, height: 1, view: false });

  for (const [name, spec] of tables) {
    require(field(name, spec.key).type === 'text', 'Missing text key');
    const values = new Set();
    for (const row of datasets.get(name).rows) {
      const key = row[spec.key];
      require(typeof key === 'string' && hasText(key) && !values.has(key), 'Invalid or duplicate key');
      values.add(key);
    }
    keys.set(name, values);
  }
  for (const [id, binding] of bindings) {
    if (!binding.optionsFrom) continue;
    const table = blocks.get(binding.optionsFrom);
    const column = table.filters.find(f => f.selector === id).field;
    const rows = datasets.get(table.dataset).rows;
    charge(rows.length);
    const values = new Set(rows.map(row => row[column]).filter(v => v != null && (typeof v !== 'string' || hasText(v))));
    require(values.size <= 2048, 'Too many selector options');
    choices.set(id, field(table.dataset, column).type);
  }

  function rule(id, depth = 0) {
    if (compiled.has(id)) return compiled.get(id);
    require(rules.has(id) && !active.has(id) && depth <= 32, 'Missing, cyclic or too deep rule: ' + id);
    active.add(id);
    const spec = rules.get(id);
    const node = visit(spec.expr, null, false, depth);
    if (spec.unit !== undefined) {
      expect(node, 'number');
      require(node.unit === undefined || node.unit === spec.unit, 'Invalid rule unit');
      node.unit = spec.unit;
    }
    require(node.height <= 32, 'Rule too deep');
    active.delete(id);
    compiled.set(id, node);
    return node;
  }

  function visit(expr, dataset, filter, depth = 0) {
    require(++nodes <= 10000 && depth <= 32, 'Expression too large');
    if (!Array.isArray(expr)) {
      return leaf(literal(expr));
    }
    const [op, id, key, measure] = expr;
    if (op === 'rule') {
      const node = rule(id, depth + 1);
      require(!dataset || !node.view, 'Row depends on an aggregate');
      return { ...node, work: 1, height: node.height + 1 };
    }
    if (op === 'visited') {
      require(pages.has(id), 'Missing visited page');
      return leaf('boolean');
    }
    if (op === 'input') {
      const block = blocks.get(id);
      require(['input', 'selector'].includes(block?.type), 'Missing control');
      if (choices.has(id)) return leaf(choices.get(id));
      if (block.type === 'input') return leaf(block.inputKind === 'date' ? 'date' : inputType(block.inputKind));
      const types = new Set(block.options.filter(o => o.value !== null).map(o => literal(o.value)));
      require(types.size === 1, 'Expected one selector value type');
      return leaf([...types][0]);
    }
    if (op === 'missing') return leaf('missing');
    if (op === 'aggregate') {
      const table = blocks.get(key);
      require(!dataset && table?.type === 'table', 'Invalid aggregate target');
      const f = measure === '*' ? null : field(table.dataset, measure);
      require(f ? f.type === 'number' : id === 'count', 'Invalid aggregate measure');
      return { ...leaf('number', id === 'count' ? undefined : f.unit), view: true,
        work: 1 + datasets.get(table.dataset).rows.length };
    }
    if (op === 'row' || op === 'cell') {
      const name = op === 'row' ? dataset : id;
      const column = op === 'row' ? id : measure;
      const f = field(name, column);
      if (op === 'cell') require(keys.get(name)?.has(key), 'Unknown row key');
      require((op === 'row' && filter) || !computed(name, column), 'Expected a source column');
      return leaf(f.type, f.unit);
    }

    const args = expr.slice(1).map(arg => visit(arg, dataset, filter, depth + 1));
    const work = 1 + args.reduce((n, a) => n + a.work, 0);
    const height = 1 + Math.max(0, ...args.map(a => a.height));
    require(work <= 1_000_000 && height <= 32, 'Expression too large');
    const units = args.slice(op === 'if' ? 1 : 0).map(a => a.unit).filter(u => u !== undefined);
    const comparison = ['eq', 'lt', 'le', 'gt', 'ge'].includes(op);
    let type = 'number', unit;
    if (comparison || ['add', 'sub', 'min', 'max', 'if'].includes(op)) {
      require(new Set(units).size <= 1, 'Incompatible units');
      if (!comparison) unit = units[0];
    }
    if (op === 'if') {
      expect(args[0], 'boolean');
      type = args[1].type === 'missing' ? args[2].type : args[1].type;
      expect(args[2], type);
    } else if (comparison) {
      const expected = args[0].type === 'missing' ? args[1].type : args[0].type;
      for (const arg of args) expect(arg, expected);
      type = 'boolean';
    } else {
      const logic = ['and', 'or', 'not'].includes(op);
      const input = logic ? 'boolean' : op === 'days' ? 'date' :
        ['date', 'concat'].includes(op) ? 'text' : 'number';
      for (const arg of args) expect(arg, input);
      if (logic) type = 'boolean';
      if (op === 'date') type = 'date';
      if (op === 'concat') type = 'text';
      if (op === 'abs' || op === 'round' || (op === 'div' && args[1].unit === undefined)) unit = args[0].unit;
      if (op === 'mul' && units.length === 1) unit = units[0];
    }
    return { type, unit, work, height, view: args.some(a => a.view) };
  }

  for (const name of rules.keys()) charge(rule(name).work);
  for (const [name, spec] of tables) {
    const rows = datasets.get(name).rows;
    for (const [id, formula] of Object.entries(spec.columns ?? {})) {
      const f = field(name, id);
      require(id !== spec.key && rows.every(r => !Object.hasOwn(r, id)), 'Column overwrites data');
      const node = visit(formula.expr, name, false);
      expect(node, f.type);
      require([formula.unit, node.unit].every(u => u === undefined || u === f.unit), 'Invalid column unit');
      charge(node.work * Math.max(1, rows.length));
    }
  }

  const evidence = live.evidence?.pages ?? [];
  require(evidence.every(s => s.length <= 65536) && evidence.reduce((n, s) => n + s.length, 0) <= 1_000_000,
    'Evidence exceeds text limit');
  const normalize = s => s.replace(/[\u0009-\u000D\u0020\u0085\u00A0\u1680\u2000-\u200A\u2028\u2029\u202F\u205F\u3000]+/gu, ' ').replace(/^ | $/g, '');
  for (const [id, b] of bindings) {
    const block = blocks.get(id);
    const { type, dataset, minimum: min, maximum: max, initial } = block;
    if (b.when) expect(rule(b.when), 'boolean');
    if (b.progress) {
      require(type === 'progress', 'Expected a progress block');
      expect(rule(b.progress), 'number');
    }
    if (b.differences) {
      require(type === 'table' && block.compare, 'Expected a comparable table');
      expect(rule(b.differences), 'boolean');
    }
    if (b.view) require(type === 'chart', 'Expected a chart');
    if (b.where !== undefined) {
      require(type === 'table', 'Expected a table');
      const node = visit(b.where, dataset, true);
      expect(node, 'boolean');
      charge(node.work * Math.max(1, datasets.get(dataset).rows.length));
    }
    if (b.startField) {
      const f = field(dataset, b.startField);
      require(type === 'chart' && f.type === 'number' && f.unit === field(dataset, block.chart.value).unit,
        'Invalid chart interval');
    }
    if (b.step) require(type === 'input' && block.inputKind === 'range' &&
      Number.isInteger(min) && Number.isInteger(max) && (max - min) % b.step === 0 &&
      (max - min) / b.step <= 10000 && (!initial || (integral(initial) && (Number(initial) - min) % b.step === 0)), 'Invalid range step');
    if (b.cite) {
      const { page, quote } = b.cite;
      require(['text', 'chart', 'progress'].includes(type) && page <= evidence.length &&
        quote.length <= 2000 && normalize(quote), 'Invalid citation');
      const text = normalize(evidence[page - 1]);
      charge(text.length);
      require(text.includes(normalize(quote)), 'Citation not found');
    }
    if (b.artwork || b.export) require(type === 'text', 'Expected a text block');
    if (b.artwork) require(b.artwork.every(band => band.points.length % 2 === 0), 'Invalid polygon');
    if (type !== 'text') continue;
    require(!block.spans || !block.text.includes('{{'), 'Formula placeholders require plain text');
    for (const match of ((block.title ?? '') + ' ' + block.text).matchAll(/\{\{([a-zA-Z0-9_-]+)\}\}/g)) {
      rule(match[1]);
      charge(32);
    }
  }
}
