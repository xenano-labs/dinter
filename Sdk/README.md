# Dinter SDK

[Leer en español](https://github.com/xenano-labs/dinter/blob/main/Sdk/README.es.md)

Build and read `.dint` files in your application. Pick one language. All three packages work locally with v1, v2 and v3 manifests.

| Runtime | Package | Includes |
|---|---|---|
| .NET 10 | `Dinter.Sdk` | Page builder, typed model, validation and evaluation |
| Node.js 22.23.4+, 24.22.1+ or 26.12.1+ | `@xenano-labs/dinter-sdk` | JavaScript, TypeScript declarations and CLI |
| Python 3.10+ | `dinter-sdk` | Library and CLI |

## Get the SDK

[Download SDK for all three languages](https://github.com/xenano-labs/dinter/releases/latest/download/Dinter-SDK.zip) · [SHA-256](https://github.com/xenano-labs/dinter/releases/latest/download/Dinter-SHA256.txt)

[.NET (ZIP)](https://github.com/xenano-labs/dinter/releases/latest/download/Dinter-NuGet.zip) · [Node.js](https://github.com/xenano-labs/dinter/releases/latest/download/Dinter-Node.tgz) · [Python (ZIP)](https://github.com/xenano-labs/dinter/releases/latest/download/Dinter-Python.zip) · [Python source](https://github.com/xenano-labs/dinter/releases/latest/download/Dinter-Python-source.tar.gz)

Dinter 3.1 supports `visited`, `sound`, `soundAt` and inline `note` in v3 documents.

For the examples below, extract the ZIP into a folder called `sdk` next to your project folder. Run commands from the project directory. If your shell does not expand `*`, replace the pattern with the extracted filename. Readers only need Dinter.

## .NET 10 · C#

```sh
dotnet add package Dinter.Sdk --source ../sdk
```

```csharp
using System;
using Dinter.Sdk;

var document = new DinterDocument("The lighthouse");
var page = document.AddPage("The signal");
page.AddHeading("The lighthouse").AddText("The light flashes three times.");
page.AddImage("../sdk/ejemplos/ladera/recursos/ladera.png", "Ladera Solar");
document.Save("sample.dint");

var saved = DinterDocument.Open("sample.dint");
foreach (var item in saved.Pages)
    Console.WriteLine(item.Title);
```

Use `AddAudio(path, title, transcript)`, `AddVideo(path, title)`, `AddLink(title, pageId)` or `AddBlock` with a `Documentos.Block`. For data and rules use the `Documentos.Document` model with its resources or pack an existing manifest.

Append these lines to the same program to try a document’s rules.

```csharp
DinterDocument.Pack("../sdk/ejemplos/v3/Decision-en.json", "decision.dint");
var decision = DinterDocument.Open("decision.dint");
var session = decision.CreateSession();
session.SetValue("n", "40");
Console.WriteLine(session.Calculate("volume").Value); // 40
foreach (var warning in decision.Review()) Console.WriteLine(warning);
```

Each session holds answers in memory. `Save` validates the package before delivery and requires a new path. `Review` checks the model and returns editorial warnings. The NuGet package shares code with the native engine and has no external dependencies.

When editing a v1 document, the SDK keeps v1 for ordinary text and page links. Adding an embedded video, chart, blank paragraph or inline link upgrades the result to v2.

## Node.js · TypeScript

```sh
npm install ../sdk/xenano-labs-dinter-sdk-*.tgz
npx --no-install dinter-js pack ../sdk/ejemplos/ladera/manifest.json solar.dint
npx --no-install dinter-js inspect solar.dint
npx --no-install dinter-js pack ../sdk/ejemplos/v3/Decision-en.json delivery.dint
```

If you have the official Dinter CLI for .NET, evaluate the file you just created with `dinter evaluate delivery.dint n=40 days=3`.

```js
import { writeFileSync } from 'node:fs';
import { pack, readPackage } from '@xenano-labs/dinter-sdk';

const bytes = pack({
  format: 'interactive-document', version: 3, title: 'The lighthouse',
  pages: [{ id: 'start', title: 'The signal', blocks: [{ type: 'text', text: 'The light flashes three times.' }] }]
});
writeFileSync('node.dint', bytes, { flag: 'wx' });
console.log(readPackage(bytes).manifest.title);
```

## Python

```sh
python -m pip install ../sdk/dinter_sdk-*.whl
dinter-py pack ../sdk/ejemplos/v3/Decision-en.json delivery-python.dint
dinter-py validate delivery-python.dint
```

```python
from dinter_sdk import pack, read_package

data = pack({
    "format": "interactive-document", "version": 3, "title": "The lighthouse",
    "pages": [{"id": "start", "title": "The signal", "blocks": [{"type": "text", "text": "The light flashes three times."}]}]
})
with open("python.dint", "xb") as file:
    file.write(data)
print(read_package(data).manifest["title"])
```

In JavaScript and Python, `pack(manifest, resources)` accepts an object or the original JSON bytes and a map of paths to bytes. Use bytes to preserve the representation of numbers and text. Both packages include the schema, `formula` and the `pack`, `inspect` and `validate` commands. To evaluate expressions against data, use the .NET SDK or the official CLI with `dinter evaluate delivery-python.dint n=40 days=3`.

## Build

For NuGet alone, run `dotnet pack Sdk/dotnet -c Release -o artifacts/sdk` from the repository root. To build the complete ZIP use .NET 10, Python 3.11 or later and Node.js with npm.

```sh
python -m pip install build
python Sdk/build.py
```

Find the packages, SHA-256 checksums and the ZIP with examples, schema, specification and optional skills under `artifacts/sdk`.
