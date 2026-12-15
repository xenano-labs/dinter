// SPDX-License-Identifier: MPL-2.0
import { existsSync, readFileSync } from 'node:fs';
import { createRequire } from 'node:module';

const require = createRequire(import.meta.url);
const Ajv2020 = require('ajv/dist/2020').default;
const installedSchema = new URL('./manifest.schema.json', import.meta.url);
const sourceSchema = new URL('../../Spec/manifest.schema.json', import.meta.url);
const schema = JSON.parse(readFileSync(existsSync(installedSchema) ? installedSchema : sourceSchema, 'utf8'));
// Expressions are variadic arrays with a single operator prefix and typed tail.
const validate = new Ajv2020({ strictTypes: false, strictTuples: false }).compile(schema);

export const MAX_MANIFEST = 4 * 1024 ** 2;
export const MAX_RESOURCE = 24 * 1024 ** 2;
export const MAX_PACKAGE = 64 * 1024 ** 2;
export const MANIFEST = 'manifest.json';
export const utf8 = new TextDecoder('utf-8', { fatal: true, ignoreBOM: true });

export class DinterError extends Error {
  constructor(message, options) {
    super(message, options);
    this.name = 'DinterError';
  }
}

export function requireDint(condition, message) {
  if (!condition) throw new DinterError(message);
}

export function resourceName(name) {
  if (typeof name !== 'string' || !name.startsWith('recursos/')) return false;
  return /\.(?:png|jpe?g|wav|mp4|pdf)$/i.test(name)
    && name.slice(9).split('/').every(part => /^[A-Za-z0-9._-]+$/.test(part) && part !== '.' && part !== '..');
}

function checkJsonTokens(source) {
  const containers = [];
  const colon = /\s*:/y;
  // JSON.parse checks syntax. This pass additionally preserves the reader's
  // duplicate-key and nesting rules, including escaped property names.
  for (const token of source.matchAll(/"(?:[^"\\]|\\[\s\S])*"|[{}\[\]]/g)) {
    const raw = token[0];
    if (raw === '{' || raw === '[') {
      containers.push(raw === '{' ? new Set() : null);
      requireDint(containers.length <= 48, 'Manifest nesting exceeds 48 levels');
    } else if (raw === '}' || raw === ']') {
      containers.pop();
    } else if (containers.at(-1)) {
      colon.lastIndex = token.index + raw.length;
      if (!colon.test(source)) continue;
      const key = JSON.parse(raw);
      const properties = containers.at(-1);
      requireDint(!properties.has(key), `Duplicate JSON property: ${key}`);
      properties.add(key);
    }
  }
}

export function parseManifest(bytes) {
  requireDint(bytes.length <= MAX_MANIFEST, 'Manifest exceeds 4 MiB');
  let manifest;
  let source;
  try {
    source = utf8.decode(bytes);
    manifest = JSON.parse(source);
  } catch (error) {
    throw new DinterError('Manifest must be UTF-8 JSON without a BOM', { cause: error });
  }
  checkJsonTokens(source);
  requireDint(validate(manifest), `Invalid manifest: ${validate.errors?.[0]?.instancePath || '/'} ${validate.errors?.[0]?.message || ''}`);

  const pages = new Set();
  const blocks = new Map();
  const resources = new Set();
  if (manifest.live?.sourcePdf) {
    requireDint(resourceName(manifest.live.sourcePdf), 'Invalid PDF path');
    resources.add(manifest.live.sourcePdf);
  }
  const all = [];
  function collect(items) {
    for (const block of items) {
      all.push(block);
      if (block.id) {
        requireDint(!blocks.has(block.id), `Duplicate block ID: ${block.id}`);
        blocks.set(block.id, block);
      }
      if (block.resource !== undefined) {
        requireDint(resourceName(block.resource), `Invalid resource path: ${block.resource}`);
        resources.add(block.resource);
      }
      if (block.blocks) collect(block.blocks);
    }
  }
  for (const page of manifest.pages) {
    requireDint(!pages.has(page.id), `Duplicate page ID: ${page.id}`);
    pages.add(page.id);
    collect(page.blocks);
  }
  const datasets = new Map(Object.entries(manifest.data ?? {}));
  const fieldTypes = new Map([...datasets].map(([id, dataset]) => {
    const fields = new Map(dataset.fields.map(field => [field.id, field.type]));
    requireDint(fields.size === dataset.fields.length, `Duplicate field in ${id}`);
    for (const row of dataset.rows) {
      for (const [name, value] of Object.entries(row)) {
        requireDint(fields.has(name) && matches(value, fields.get(name)), `Invalid value in ${id}.${name}`);
      }
    }
    return [id, fields];
  }));
  for (const block of all) {
    for (const item of [block, ...(block.spans ?? [])]) {
      if (item.page !== undefined) requireDint(pages.has(item.page), `Unknown page: ${item.page}`);
      if (item.url !== undefined) validateUrl(item.url);
      if (item.note !== undefined) requireDint(manifest.version === 3 && /[^\u0009-\u000D\u0020\u0085\u00A0\u1680\u2000-\u200A\u2028\u2029\u202F\u205F\u3000]/u.test(item.note) && item.note.length <= 2000, 'Invalid note');
    }
    const fields = fieldTypes.get(block.dataset);
    if (block.dataset !== undefined) requireDint(fields, `Unknown dataset: ${block.dataset}`);
    if (block.type === 'metric') {
      const table = blocks.get(block.table);
      requireDint(table?.type === 'table', `Unknown table: ${block.table}`);
      requireDint(block.operation === 'count' || fieldTypes.get(table.dataset)?.get(block.field) === 'number',
        `Metric needs a numeric field: ${block.field}`);
    }
    if (block.type === 'chart') {
      requireDint(fields?.get(block.chart.category) === 'text' && fields.get(block.chart.value) === 'number',
        'Chart requires a text category and a numeric measure');
    }
    if (block.type !== 'table') continue;
    for (const column of [...(block.columns ?? []), ...(block.details ?? [])]) {
      requireDint(fields?.has(column), `Unknown column: ${column}`);
    }
    if (block.columns) requireDint(new Set(block.columns).size === block.columns.length, 'Duplicate table column');
    for (const filter of block.filters ?? []) {
      const control = blocks.get(filter.selector);
      const type = fields?.get(filter.field);
      requireDint(type && control && (control.type === 'selector' ? control.options.every(option => matches(option.value, type))
        : control.type === 'input' && inputType(control.inputKind) === type), `Invalid filter: ${filter.selector}`);
    }
  }
  const live = manifest.live ?? {};
  const rules = new Map(Object.entries(live.rules ?? {}));
  const seen = new Set();
  const active = new Set();
  function visit(expr, depth = 1) {
    requireDint(depth <= 32, 'Live expression nesting exceeds 32');
    if (!Array.isArray(expr)) return;
    const [op, id] = expr;
    if (op === 'rule') {
      requireDint(rules.has(id) && !active.has(id), 'Missing or cyclic rule');
      if (!seen.has(id)) {
        active.add(id);
        visit(rules.get(id).expr, depth + 1);
        active.delete(id);
        seen.add(id);
      }
    } else if (op === 'visited') {
      requireDint(expr.length === 2 && pages.has(id), 'Missing visited page');
    } else if (op === 'input') {
      requireDint(['input', 'selector'].includes(blocks.get(id)?.type), 'Missing control');
    } else {
      for (const arg of expr.slice(1)) if (Array.isArray(arg)) visit(arg, depth + 1);
    }
  }
  for (const rule of rules.values()) visit(rule.expr);
  for (const [name, spec] of Object.entries(live.datasets ?? {})) {
    const data = datasets.get(name);
    requireDint(fieldTypes.get(name)?.get(spec.key) === 'text', 'Missing text key');
    const keys = new Set();
    for (const row of data.rows) {
      const key = row[spec.key];
      requireDint(typeof key === 'string' && key.trim() && !keys.has(key), 'Invalid or duplicate key');
      keys.add(key);
    }
    for (const [field, rule] of Object.entries(spec.columns ?? {})) {
      requireDint(fieldTypes.get(name).has(field) && data.rows.every(r => !Object.hasOwn(r, field)), 'Invalid computed column');
      visit(rule.expr);
    }
  }
  const sounds = new Set();
  for (const page of manifest.pages) {
    const cues = page.blocks.filter(b => b.type === 'audio' && b.id && live.bindings?.[b.id]?.sound);
    requireDint(cues.length <= 4, 'Too many sounds on this page');
    for (const b of cues) {
      sounds.add(b.id);
      const at = live.bindings[b.id].soundAt;
      if (at) requireDint(page.blocks.some(t => t.type === 'text' && t.id === at), 'Expected a local text anchor');
    }
  }
  for (const [name, spec] of Object.entries(live.bindings ?? {})) {
    if (spec.soundAt) requireDint(spec.sound, "Missing sound mode");
    if (spec.sound) requireDint(sounds.has(name), 'Expected a page audio block');
    requireDint(blocks.has(name), 'Unknown binding target');
    for (const id of [spec.when, spec.progress, spec.differences]) {
      requireDint(id === undefined || rules.has(id), 'Unknown binding rule');
    }
    if (spec.optionsFrom) {
      const selector = blocks.get(name), table = blocks.get(spec.optionsFrom);
      const filters = table?.filters?.filter(f => f.selector === name) ?? [];
      requireDint(selector.type === 'selector' && selector.options.length === 1 && selector.options[0].value === null &&
        table?.type === 'table' && filters.length === 1 &&
        !Object.hasOwn(live.datasets?.[table.dataset]?.columns ?? {}, filters[0].field), 'Invalid selector source');
    }
    if (spec.view) requireDint(blocks.get(spec.view)?.type === 'table' &&
      blocks.get(spec.view).dataset === blocks.get(name).dataset, 'Invalid chart view');
    if (spec.where !== undefined) visit(spec.where);
  }
  return { manifest, resources };
}

function matches(value, type) {
  if (value === null) return true;
  return type === 'text' ? typeof value === 'string'
    : type === 'number' ? typeof value === 'number' && Number.isFinite(value)
    : type === 'boolean' && typeof value === 'boolean';
}

function inputType(kind) {
  if (kind === 'number' || kind === 'range') return 'number';
  return kind === 'checkbox' || kind === 'switch' ? 'boolean' : 'text';
}

function validateUrl(value) {
  const url = URL.parse(value);
  requireDint(url && (url.protocol === 'http:' || url.protocol === 'https:') && !url.username && !url.password,
    'External links require HTTP or HTTPS without credentials');
}

export function validateResource(name, content) {
  const extension = name.slice(name.lastIndexOf('.') + 1).toLowerCase();
  const prefix = (start, end, value) => content.subarray(start, end).equals(Buffer.from(value));
  requireDint(content.length <= MAX_RESOURCE, `Resource exceeds 24 MiB: ${name}`);
  if (extension === 'pdf') {
    requireDint(prefix(0, 5, '%PDF-') && content.subarray(-1024).includes('%%EOF'), 'Invalid PDF');
    return;
  }
  if (extension === 'mp4') {
    requireDint(content.length >= 12 && prefix(4, 8, 'ftyp'), `Invalid MP4: ${name}`);
    return;
  }
  if (extension === 'wav') {
    requireDint(content.length > 44 && prefix(0, 4, 'RIFF') && prefix(8, 16, 'WAVEfmt ')
      && prefix(36, 40, 'data') && content.readUInt32LE(4) === content.length - 8
      && content.readUInt32LE(16) === 16 && content.readUInt16LE(20) === 1
      && content.readUInt16LE(34) === 16 && content.readUInt32LE(40) === content.length - 44, `Invalid PCM WAV: ${name}`);
    const channels = content.readUInt16LE(22);
    const rate = content.readUInt32LE(24);
    const frame = content.readUInt16LE(32);
    requireDint((channels === 1 || channels === 2) && rate >= 8000 && rate <= 48000
      && frame === channels * 2 && content.readUInt32LE(28) === rate * frame
      && (content.length - 44) % frame === 0, `Invalid PCM WAV: ${name}`);
    return;
  }
  let dimensions;
  if (extension === 'png') {
    requireDint(content.length >= 33 && prefix(0, 8, [137, 80, 78, 71, 13, 10, 26, 10])
      && content.readUInt32BE(8) === 13 && prefix(12, 16, 'IHDR'), `Invalid PNG: ${name}`);
    dimensions = [content.readUInt32BE(16), content.readUInt32BE(20)];
  } else {
    dimensions = jpegDimensions(content, name);
  }
  const [width, height] = dimensions;
  requireDint(width > 0 && height > 0 && width <= 16000 && height <= 16000
    && width * height <= 48_000_000, `Invalid image dimensions: ${name}`);
}

function jpegDimensions(bytes, name) {
  requireDint(bytes[0] === 255 && bytes[1] === 216, `Invalid JPEG: ${name}`);
  let offset = 2;
  while (offset + 2 < bytes.length && bytes[offset] === 255) {
    while (bytes[offset] === 255) offset++;
    const marker = bytes[offset++];
    if (marker === 218 || marker === 217 || offset + 2 > bytes.length) break;
    const length = bytes.readUInt16BE(offset);
    if (length < 2 || offset + length > bytes.length) break;
    if (marker >= 192 && marker <= 207 && ![196, 200, 204].includes(marker) && length >= 8) {
      return [bytes.readUInt16BE(offset + 5), bytes.readUInt16BE(offset + 3)];
    }
    offset += length;
  }
  throw new DinterError(`Invalid JPEG: ${name}`);
}
