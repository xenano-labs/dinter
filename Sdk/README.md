# Dinter SDK

[Español](README.es.md)

[Download SDK 0.2.0](https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Dinter-SDK-0.2.0.zip) and extract the ZIP. You can also build it with `python Sdk/build.py` from the repository root. Find the package in `artifacts/sdk`. The `ejemplos/v3` folder contains a comparison, a catalogue and a cinema simulator in English and Spanish.

Use `formula(["mul", ["input", "n"], 2], "€")` in JavaScript or Python to construct a rule. Run `dinter evaluate Decision-en.dint n=40 days=3` with the .NET CLI to check results. The SDK validates structure. The reference engine checks expression types, cycles and dependencies.

Read and write native `.dint` packages with v1, v2 and v3 manifests. The SDK includes a Node.js library and CLI with TypeScript declarations, and a Python library and CLI. Both use the [official schema](https://github.com/xenano-labs/dinter/blob/main/Spec/manifest.schema.json).

## Install and use

Use an updated Node.js 22, 24 or 26 release, or Python 3.10 or later. Install the package for your language from the SDK ZIP. npm or pip fetches dependencies at installation. Reading and writing documents then runs locally.

```sh
npm install ./xenano-labs-dinter-sdk-0.2.0.tgz
npx --no-install dinter-js pack ejemplos/ladera/manifest.json report.dint
npx --no-install dinter-js inspect report.dint
```

```sh
python -m pip install ./dinter_sdk-0.2.0-py3-none-any.whl
dinter-py pack ejemplos/ladera/manifest.json report.dint
dinter-py inspect report.dint
```

Both tools also support `validate report.dint`. `pack` reads referenced assets alongside the manifest under `recursos/` and writes a new file. `inspect` returns the JSON manifest and the resource inventory with sizes and SHA-256 hashes.

### Use from code

```js
import { readFileSync, writeFileSync } from 'node:fs';
import { pack, readPackage } from '@xenano-labs/dinter-sdk';

const { manifest, manifestBytes, resources } = readPackage(readFileSync('report.dint'));
console.log(manifest.title);
writeFileSync('copy.dint', pack(manifestBytes, resources), { flag: 'wx' });
```

```python
from pathlib import Path
from dinter_sdk import pack, read_package

document = read_package(Path("report.dint").read_bytes())
print(document.manifest["title"])
with Path("copy.dint").open("xb") as target:
    target.write(pack(document.manifest_bytes, document.resources))
```

To create a document from scratch, pass a manifest object or JSON bytes and a map of resource paths to bytes to `pack(manifest, resources)`. Pass JSON bytes when the exact representation of numbers and text matters.

## Scope and build

The SDK checks the Brotli container, JSON Schema, references, resources and size limits. Use the [official .NET CLI](https://github.com/xenano-labs/dinter/blob/main/Tool/Program.cs) for the full authoring and document model checks. It also opens legacy ZIP `.dinter` and can convert them to the native container with `repack`. The JavaScript SDK targets Node.js.

From the repository root, install the Python `build` package and run `python Sdk/build.py` to produce the two packages under `artifacts/sdk`. Both packages include the same official schema and MPL 2.0 license.
