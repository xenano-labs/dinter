# SDK de Dinter

[English](README.md)

Lee y crea paquetes nativos `.dint` con manifiestos v1 o v2. El SDK incluye una biblioteca y una CLI para Node.js, con tipos para TypeScript, y otra para Python. Ambas usan el [esquema oficial](https://github.com/xenano-labs/dinter/blob/main/Spec/manifest.schema.json).

## Instalar y usar

[Descarga el ZIP del SDK](https://github.com/xenano-labs/dinter/releases/download/sdk-v0.1.0/Dinter-SDK-0.1.0.zip), descomprímelo y abre una terminal en la carpeta extraída.

Usa una versión actualizada de Node.js 22, 24 o 26, o Python 3.10 o posterior. Instala el paquete de tu lenguaje desde el ZIP del SDK. npm o pip descargan las dependencias en la instalación. Después los comandos funcionan localmente.

```sh
npm install ./xenano-labs-dinter-sdk-0.1.0.tgz
npx --no-install dinter-js pack ejemplos/ladera/manifest.json informe.dint
npx --no-install dinter-js inspect informe.dint
```

```sh
python -m pip install ./dinter_sdk-0.1.0-py3-none-any.whl
dinter-py pack ejemplos/ladera/manifest.json informe.dint
dinter-py inspect informe.dint
```

Los dos comandos ofrecen también `validate informe.dint`. `pack` lee los recursos referenciados al lado del manifiesto, bajo `recursos/`, y escribe un archivo nuevo. `inspect` devuelve el manifiesto JSON y el inventario de recursos con tamaños y SHA-256.

### Integración desde código

```js
import { readFileSync, writeFileSync } from 'node:fs';
import { pack, readPackage } from '@xenano-labs/dinter-sdk';

const { manifest, manifestBytes, resources } = readPackage(readFileSync('informe.dint'));
console.log(manifest.title);
writeFileSync('copia.dint', pack(manifestBytes, resources), { flag: 'wx' });
```

```python
from pathlib import Path
from dinter_sdk import pack, read_package

document = read_package(Path("informe.dint").read_bytes())
print(document.manifest["title"])
with Path("copia.dint").open("xb") as target:
    target.write(pack(document.manifest_bytes, document.resources))
```

Para crear un documento desde cero, usa `pack(manifest, resources)` con un objeto o los bytes JSON del manifiesto y un mapa de rutas de recursos a bytes. Pasa los bytes JSON cuando necesites conservar la representación exacta de los números y el texto.

## Alcance y compilación

El SDK comprueba el contenedor Brotli, el esquema, referencias, recursos y límites de tamaño. Para comprobar todas las reglas de autoría y del modelo usa también la [CLI oficial de .NET](https://github.com/xenano-labs/dinter/blob/main/Tool/Program.cs). Esa CLI puede abrir paquetes ZIP heredados `.dinter` y convertirlos al contenedor actual con `repack`. El SDK JavaScript está destinado a Node.js.

Desde la raíz del código fuente, instala `build` de Python y ejecuta `python Sdk/build.py` para generar los dos paquetes en `artifacts/sdk`. Ambos incluyen la misma copia del esquema oficial y la licencia MPL 2.0.
