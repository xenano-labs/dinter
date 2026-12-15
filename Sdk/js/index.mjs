// SPDX-License-Identifier: MPL-2.0
import { createHash } from 'node:crypto';
import { brotliCompressSync, brotliDecompressSync, constants } from 'node:zlib';
import {
  DinterError, MANIFEST, MAX_MANIFEST, MAX_PACKAGE, MAX_RESOURCE,
  parseManifest, requireDint, resourceName, utf8, validateResource,
} from './contract.mjs';

export { DinterError };

function checkEvidence(manifest, name, bytes) {
  const live = manifest.live;
  if (live?.evidence && name === live.sourcePdf)
    requireDint(createHash('sha256').update(bytes).digest('hex') === live.evidence.sha256.toLowerCase(),
      'PDF does not match evidence');
}

const MAGIC = Buffer.from('DINT\r\n\x1a\n', 'ascii');
const HEADER = 21;
const MAX_INDEX = 8 * 1024 ** 2;
const MAX_ENTRIES = 65_535;
const COMPRESS = { params: { [constants.BROTLI_PARAM_QUALITY]: 6 } };

function inflate(compressed, size) {
  requireDint(compressed.length > 0 && compressed.length <= size + 65_536, 'Invalid compressed Dinter length');
  let result;
  try {
    result = brotliDecompressSync(compressed, { info: true, maxOutputLength: Math.max(1, size) });
  } catch (error) {
    throw new DinterError('Invalid Brotli stream', { cause: error });
  }
  requireDint(result.buffer.length === size && result.engine.bytesWritten === compressed.length, 'Invalid Brotli stream length');
  return result.buffer;
}

function readIndex(file) {
  requireDint(file.length > HEADER && file.length <= MAX_PACKAGE && file.subarray(0, 8).equals(MAGIC)
    && file[8] === 1, 'Expected a native Dinter revision 1 package (up to 64 MiB)');
  const indexOffset = file.readBigUInt64LE(9);
  const indexSize = file.readUInt32LE(17);
  requireDint(indexOffset >= BigInt(HEADER) && indexOffset < BigInt(file.length)
    && indexSize >= 4 && indexSize <= MAX_INDEX, 'Invalid Dinter directory header');
  const end = Number(indexOffset);
  const index = inflate(file.subarray(end), indexSize);
  const count = index.readUInt32LE(0);
  requireDint(count > 0 && count <= MAX_ENTRIES, 'Invalid Dinter entry count');

  const entries = new Map();
  let cursor = 4;
  let offset = HEADER;
  let total = 0;
  for (let entry = 0; entry < count; entry++) {
    requireDint(cursor + 2 <= index.length, 'Truncated Dinter directory');
    const nameSize = index.readUInt16LE(cursor);
    cursor += 2;
    requireDint(nameSize > 0 && cursor + nameSize + 8 <= index.length, 'Invalid Dinter entry name length');
    let name;
    try {
      name = utf8.decode(index.subarray(cursor, cursor + nameSize));
    } catch (error) {
      throw new DinterError('Invalid UTF-8 entry name', { cause: error });
    }
    cursor += nameSize;
    const size = index.readUInt32LE(cursor);
    const packed = index.readUInt32LE(cursor + 4);
    cursor += 8;
    requireDint((name === MANIFEST || resourceName(name)) && !entries.has(name), `Invalid or duplicate Dinter entry: ${name}`);
    total += size;
    requireDint(size <= (name === MANIFEST ? MAX_MANIFEST : MAX_RESOURCE) && total <= MAX_PACKAGE
      && packed > 0 && packed <= size + 65_536 && offset + packed <= end, `Invalid Dinter entry size: ${name}`);
    entries.set(name, { size, from: offset, to: offset + packed });
    offset += packed;
  }
  requireDint(cursor === index.length && offset === end && entries.has(MANIFEST), 'Invalid Dinter directory layout');
  return entries;
}

export function readPackage(bytes) {
  requireDint(bytes instanceof Uint8Array && bytes.length <= MAX_PACKAGE, 'Expected a byte array of at most 64 MiB');
  const file = Buffer.from(bytes);
  const entries = readIndex(file);
  const read = ({ from, to, size }) => inflate(file.subarray(from, to), size);
  const manifestBytes = read(entries.get(MANIFEST));
  const { manifest, resources: expected } = parseManifest(manifestBytes);
  requireDint(entries.size === expected.size + 1 && [...expected].every(name => entries.has(name)),
    'Package resources do not match the manifest');
  const resources = new Map();
  for (const name of expected) {
    const content = read(entries.get(name));
    validateResource(name, content);
    checkEvidence(manifest, name, content);
    resources.set(name, content);
  }
  return { manifest, manifestBytes, resources };
}

export function formula(expr, unit, source) {
  return { expr, ...(unit ? { unit } : {}), ...(source ? { source } : {}) };
}

export function pack(manifest, resources = new Map()) {
  const manifestBytes = manifest instanceof Uint8Array ? Buffer.from(manifest) : Buffer.from(JSON.stringify(manifest), 'utf8');
  const { manifest: parsed, resources: expected } = parseManifest(manifestBytes);
  requireDint(resources instanceof Map && resources.size === expected.size && [...expected].every(name => resources.has(name)),
    'Supplied resources do not match the manifest');
  requireDint(resources.size + 1 <= MAX_ENTRIES, 'Too many Dinter entries');
  const files = [[MANIFEST, manifestBytes]];
  let total = manifestBytes.length;
  for (const name of [...expected].sort()) {
    const input = resources.get(name);
    requireDint(input instanceof Uint8Array && input.length <= MAX_RESOURCE, `Expected a byte array of at most 24 MiB: ${name}`);
    total += input.length;
    requireDint(total <= MAX_PACKAGE, 'Uncompressed package exceeds 64 MiB');
    const bytes = Buffer.from(input);
    validateResource(name, bytes);
    checkEvidence(parsed, name, bytes);
    files.push([name, bytes]);
  }

  const header = Buffer.alloc(HEADER);
  MAGIC.copy(header);
  header[8] = 1;
  const count = Buffer.alloc(4);
  count.writeUInt32LE(files.length);
  const records = [count];
  const streams = [header];
  let position = HEADER;
  let indexSize = 4;
  for (const [name, bytes] of files) {
    const key = Buffer.from(name, 'utf8');
    indexSize += key.length + 10;
    requireDint(key.length <= 65_535 && indexSize <= MAX_INDEX, 'Dinter directory too large');
    const compressed = brotliCompressSync(bytes, COMPRESS);
    const record = Buffer.alloc(10 + key.length);
    record.writeUInt16LE(key.length);
    key.copy(record, 2);
    record.writeUInt32LE(bytes.length, 2 + key.length);
    record.writeUInt32LE(compressed.length, 6 + key.length);
    records.push(record);
    streams.push(compressed);
    position += compressed.length;
  }
  const index = brotliCompressSync(Buffer.concat(records, indexSize), COMPRESS);
  requireDint(position + index.length <= MAX_PACKAGE, 'Package exceeds 64 MiB');
  header.writeBigUInt64LE(BigInt(position), 9);
  header.writeUInt32LE(indexSize, 17);
  return Buffer.concat([...streams, index], position + index.length);
}
