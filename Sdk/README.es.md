# SDK de Dinter

[Read in English](https://github.com/xenano-labs/dinter/blob/main/Sdk/README.md)

Crea y lee archivos `.dint` desde tu aplicación. Elige un solo lenguaje. Los tres paquetes funcionan en local y admiten los manifiestos v1, v2 y v3.

| Entorno | Paquete | Qué incluye |
|---|---|---|
| .NET 10 | `Dinter.Sdk` | Creador de páginas, modelo tipado, validación y cálculo |
| Node.js 22.23.4+, 24.22.1+ o 26.12.1+ | `@xenano-labs/dinter-sdk` | JavaScript, tipos TypeScript y CLI |
| Python 3.10+ | `dinter-sdk` | Biblioteca y CLI |

## Obtener el SDK

[Descarga el SDK para los tres lenguajes](https://github.com/xenano-labs/dinter/releases/latest/download/Dinter-SDK.zip) · [SHA-256](https://github.com/xenano-labs/dinter/releases/latest/download/Dinter-SHA256.txt)

[.NET (ZIP)](https://github.com/xenano-labs/dinter/releases/latest/download/Dinter-NuGet.zip) · [Node.js](https://github.com/xenano-labs/dinter/releases/latest/download/Dinter-Node.tgz) · [Python (ZIP)](https://github.com/xenano-labs/dinter/releases/latest/download/Dinter-Python.zip) · [Fuentes de Python](https://github.com/xenano-labs/dinter/releases/latest/download/Dinter-Python-source.tar.gz)

Dinter 3.1 admite `visited`, `sound`, `soundAt` y notas en el texto mediante `note` en documentos v3.

En los ejemplos, extrae el ZIP en una carpeta `sdk` junto a tu proyecto. Ejecuta los comandos desde el directorio del proyecto. Si tu terminal no expande `*`, sustituye el patrón por el nombre del archivo extraído. El lector final solo necesita Dinter.

## .NET 10 · C#

```sh
dotnet add package Dinter.Sdk --source ../sdk
```

```csharp
using System;
using Dinter.Sdk;

var document = new DinterDocument("El faro");
var page = document.AddPage("La señal");
page.AddHeading("El faro").AddText("La luz parpadea tres veces.");
page.AddImage("../sdk/ejemplos/ladera/recursos/ladera.png", "Ladera Solar");
document.Save("sample.dint");

var saved = DinterDocument.Open("sample.dint");
foreach (var item in saved.Pages)
    Console.WriteLine(item.Title);
```

Puedes usar `AddAudio(ruta, título, transcripción)`, `AddVideo(ruta, título)`, `AddLink(título, idPágina)` o `AddBlock` con un `Documentos.Block`. Para trabajar con datos y reglas, usa el modelo `Documentos.Document` con sus recursos o empaqueta un manifiesto existente.

Añade estas líneas al mismo programa para probar las reglas de un documento.

```csharp
DinterDocument.Pack("../sdk/ejemplos/v3/Decision-es.json", "decision.dint");
var decision = DinterDocument.Open("decision.dint");
var session = decision.CreateSession();
session.SetValue("n", "40");
Console.WriteLine(session.Calculate("volume").Value); // 40
foreach (var warning in decision.Review()) Console.WriteLine(warning);
```

Cada sesión conserva las respuestas en memoria. `Save` valida el paquete antes de entregarlo y exige una ruta nueva. `Review` revisa el modelo y devuelve avisos editoriales. El paquete NuGet comparte código con el motor nativo y se instala sin dependencias externas.

Al editar un documento v1, el SDK conserva su versión al añadir texto ordinario o enlaces entre páginas. Al incorporar un vídeo incrustado, un gráfico, un párrafo en blanco o un enlace dentro del texto, el resultado pasa a v2.

## Node.js · TypeScript

```sh
npm install ../sdk/xenano-labs-dinter-sdk-*.tgz
npx --no-install dinter-js pack ../sdk/ejemplos/ladera/manifest.json solar.dint
npx --no-install dinter-js inspect solar.dint
npx --no-install dinter-js pack ../sdk/ejemplos/v3/Decision-es.json delivery.dint
```

Si tienes la CLI oficial de Dinter para .NET, evalúa el archivo que acabas de crear con `dinter evaluate delivery.dint n=40 days=3`.

```js
import { writeFileSync } from 'node:fs';
import { pack, readPackage } from '@xenano-labs/dinter-sdk';

const bytes = pack({
  format: 'interactive-document', version: 3, title: 'El faro',
  pages: [{ id: 'start', title: 'La señal', blocks: [{ type: 'text', text: 'La luz parpadea tres veces.' }] }]
});
writeFileSync('node.dint', bytes, { flag: 'wx' });
console.log(readPackage(bytes).manifest.title);
```

## Python

```sh
python -m pip install ../sdk/dinter_sdk-*.whl
dinter-py pack ../sdk/ejemplos/v3/Decision-es.json delivery-python.dint
dinter-py validate delivery-python.dint
```

```python
from dinter_sdk import pack, read_package

data = pack({
    "format": "interactive-document", "version": 3, "title": "El faro",
    "pages": [{"id": "start", "title": "La señal", "blocks": [{"type": "text", "text": "La luz parpadea tres veces."}]}]
})
with open("python.dint", "xb") as file:
    file.write(data)
print(read_package(data).manifest["title"])
```

En JavaScript y Python, `pack(manifest, resources)` admite un objeto o los bytes JSON originales y un mapa de rutas a bytes. Usa los bytes para preservar la representación de números y texto. Ambos paquetes incluyen el esquema, `formula` y los comandos `pack`, `inspect` y `validate`. Para evaluar expresiones con datos reales usa el SDK .NET o la CLI oficial con `dinter evaluate delivery-python.dint n=40 days=3`.

## Compilar

Para generar solo el NuGet, ejecuta `dotnet pack Sdk/dotnet -c Release -o artifacts/sdk` desde la raíz. Para generar el ZIP completo necesitas .NET 10, Python 3.11 o posterior y Node.js con npm.

```sh
python -m pip install build
python Sdk/build.py
```

En `artifacts/sdk` encontrarás los paquetes, sus huellas SHA-256 y el ZIP con ejemplos, esquema, especificación y skills opcionales.
