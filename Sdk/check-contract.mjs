// SPDX-License-Identifier: MPL-2.0
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { DinterError, pack, readPackage } from './js/index.mjs';

for (const { name, manifest, valid, pdf } of JSON.parse(readFileSync(process.argv[2], 'utf8'))) {
  const assets = new Map(pdf ? [['recursos/source.pdf', Buffer.from(pdf)]] : []);
  if (valid) assert.deepEqual(readPackage(pack(manifest, assets)).manifest, manifest, name);
  else assert.throws(() => pack(manifest, assets), DinterError, name);
}
for (const path of process.argv.slice(3)) readPackage(readFileSync(path));
