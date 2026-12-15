// SPDX-License-Identifier: MPL-2.0
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { DinterError, pack, readPackage } from './js/index.mjs';

for (const { name, manifest, valid, pdf, raw, archive } of JSON.parse(readFileSync(process.argv[2], 'utf8'))) {
  const assets = new Map(pdf ? [['recursos/source.pdf', Buffer.from(pdf)]] : []);
  const source = raw ? Buffer.from(raw) : manifest;
  if (valid) {
    const result = readPackage(pack(source, assets));
    assert.deepEqual(result.manifest, manifest, name);
    if (archive) {
      assert.deepEqual(result.manifestBytes, source, name);
      assert.deepEqual(readPackage(readFileSync(archive)).manifestBytes, source, name);
    }
  } else {
    assert.throws(() => pack(source, assets), DinterError, name);
    if (archive) assert.throws(() => readPackage(readFileSync(archive)), DinterError, name);
  }
}
for (const path of process.argv.slice(3)) readPackage(readFileSync(path));
