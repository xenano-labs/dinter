#!/usr/bin/env node
// SPDX-License-Identifier: MPL-2.0
import { closeSync, existsSync, fstatSync, openSync, readSync, realpathSync, unlinkSync, writeFileSync } from 'node:fs';
import { dirname, extname, isAbsolute, relative, resolve, sep } from 'node:path';
import { createHash } from 'node:crypto';
import { MAX_MANIFEST, MAX_PACKAGE, MAX_RESOURCE, parseManifest, requireDint } from './contract.mjs';
import { pack, readPackage } from './index.mjs';

function readFile(path, limit) {
  const file = openSync(path, 'r');
  try {
    const stat = fstatSync(file);
    requireDint(stat.isFile() && stat.size <= limit, `Invalid or oversized file: ${path}`);
    const bytes = Buffer.alloc(stat.size);
    let position = 0;
    while (position < bytes.length) {
      const read = readSync(file, bytes, position, bytes.length - position);
      requireDint(read > 0, `File changed while reading: ${path}`);
      position += read;
    }
    requireDint(readSync(file, Buffer.alloc(1)) === 0, `File changed while reading: ${path}`);
    return bytes;
  } finally {
    closeSync(file);
  }
}

function assetPath(root, name) {
  const candidate = realpathSync(resolve(root, name));
  const child = relative(root, candidate);
  requireDint(child && !isAbsolute(child) && child !== '..' && !child.startsWith('..' + sep), `Resource escapes the manifest directory: ${name}`);
  return candidate;
}

function writeNewFile(path, bytes) {
  const file = openSync(path, 'wx');
  try {
    writeFileSync(file, bytes);
  } catch (error) {
    closeSync(file);
    if (existsSync(path)) unlinkSync(path);
    throw error;
  }
  closeSync(file);
}

const [action, source, target, ...extra] = process.argv.slice(2);
try {
  if (action === 'pack' && source && target && !extra.length) {
    requireDint(extname(target).toLowerCase() === '.dint', 'Output extension must be .dint');
    const bytes = readFile(source, MAX_MANIFEST);
    const { resources } = parseManifest(bytes);
    const root = realpathSync(dirname(resolve(source)));
    let remaining = MAX_PACKAGE - bytes.length;
    const assets = new Map();
    for (const name of resources) {
      const content = readFile(assetPath(root, name), Math.min(remaining, MAX_RESOURCE));
      remaining -= content.length;
      assets.set(name, content);
    }
    writeNewFile(target, pack(bytes, assets));
    console.log(`Created: ${target}`);
  } else if (['inspect', 'validate'].includes(action) && source && !target) {
    const result = readPackage(readFile(source, MAX_PACKAGE));
    if (action === 'validate') console.log(`Valid package: ${result.manifest.title}`);
    else console.log(JSON.stringify({
      manifest: result.manifest,
      resources: [...result.resources].map(([path, bytes]) => ({
        path, bytes: bytes.length, sha256: createHash('sha256').update(bytes).digest('hex'),
      })),
    }, null, 2));
  } else {
    console.error('dinter-js pack manifest.json output.dint\ndinter-js inspect input.dint\ndinter-js validate input.dint');
    process.exitCode = action === '--help' ? 0 : 2;
  }
} catch (error) {
  console.error(error.message);
  process.exitCode = 1;
}
