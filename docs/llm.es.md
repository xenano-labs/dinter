[Read in English](llm.en.md)

# Crear y leer documentos Dinter con un LLM

Dinter está pensado para que un asistente o un programa **genere el documento directamente a partir de datos**. Por eso el flujo de trabajo usa un manifiesto JSON y recursos locales, sin un editor dedicado. El esquema define qué contienen las vistas y cómo funcionan los controles. El empaquetador valida y crea el archivo. El visor lee ese archivo y ejecuta sus controles nativos sin conexión.

## Darle a un asistente lo que necesita

Para crear un documento, adjunta el [esquema JSON v1](../Spec/manifest.schema.json), un [manifiesto de ejemplo](../Examples/ladera/manifest.json) y los datos e imágenes de tu informe. Si el asistente puede consultar URLs, puedes compartir [el índice de integración](../llms.txt). Si dispone de herramientas para ejecutar comandos, dale acceso al empaquetador Dinter. La extensión y el índice ayudan a identificar el formato, pero el asistente necesita poder acceder al archivo o recibir una representación que pueda leer.

Para una integración propia, ofrece estas tres operaciones. La CLI acepta los nombres en español y en inglés.

| Operación | Entrada | Salida |
|---|---|---|
| **empaquetar / pack** | Manifiesto JSON y recursos locales junto a él | Archivo .dint |
| **validar / validate** | Archivo .dint | Resultado de la comprobación |
| **inspeccionar / inspect --json** | Archivo .dint interactivo v1 | JSON con el manifiesto y el inventario de recursos |

## Pedirle que cree un .dint

> Crea un documento interactivo Dinter v1 con los datos adjuntos. Usa el esquema y el manifiesto de ejemplo. Organiza el informe en Portada, Producción y Criterios. Añade un filtro por estado, una tabla ordenable y un total que se recalcule con las filas visibles. Conserva los números y las unidades del origen. Si puedes ejecutar la CLI, empaqueta y valida el resultado y adjunta Informe.dint. Si tu entorno solo permite texto, entrega el manifiesto JSON y la lista de recursos locales necesarios.

Si el asistente devuelve **manifest.json** y recursos, colócalos en la misma carpeta respetando las rutas indicadas, como **recursos/portada.png**. Elige un nombre de salida nuevo. Con el SDK de .NET instalado, ejecuta el comando desde el repositorio en Bash o PowerShell 7 o posterior.

~~~sh
dotnet run --project Tool -- empaquetar ./manifest.json ./Informe.dint && dotnet run --project Tool -- validar ./Informe.dint
~~~

El operador `&&` ejecuta la validación solo si se completa el empaquetado. En Windows PowerShell 5.1, ejecuta los comandos por separado y valida solo si el empaquetador indica que ha creado el archivo. El empaquetador trabaja a partir de JSON válido y los recursos referenciados. Una respuesta en texto o un HTML al que se le cambia el nombre no produce un paquete válido.

## Añadir imágenes y vídeo

> Usa el PNG o JPEG adjunto como ilustración de portada. Añade una descripción breve y empaqueta la imagen para que se pueda ver sin conexión. En Criterios, añade un bloque de vídeo con la URL HTTPS directa al MP4 que te he dado y un título descriptivo. Mantén legibles el texto y los datos sin conexión.

Usa un bloque `image` con una ruta relativa al manifiesto y una descripción. El empaquetador incluye el PNG o JPEG referenciado. Para un MP4, usa un bloque `video` con un título y una URL HTTPS directa sin credenciales. Para el reproductor oficial de YouTube, usa la URL de Compartir en un bloque `link`. Si tienes permiso para distribuir un MP4 y quieres habilitar la descarga, indica en `offlineBytes` su tamaño exacto (máximo 128 MiB). Incluye ese campo solo cuando el autor confirma el permiso y proporciona el tamaño en bytes.

```json
[
  { "type": "image", "resource": "recursos/ladera.png", "text": "Ilustración de la planta solar" },
  { "type": "video", "title": "Vista de la planta solar", "url": "https://example.com/solar.mp4" },
  { "type": "link", "title": "Reproducir el vídeo de ejemplo de YouTube", "url": "https://youtu.be/M7lc1UVf-VE" }
]
```

El `.dint` guarda la URL del vídeo. Con conexión, Windows y Android pueden reproducirlo dentro del documento. Los archivos MP4 directos de más de 128 MiB pueden pasar la validación del paquete, pero el visor de Windows los rechaza al intentar reproducirlos. Linux, macOS y iOS ofrecen un enlace externo. Al inspeccionar el documento para un asistente, el JSON devuelve el inventario de recursos y la URL del vídeo. Facilítale también los archivos multimedia si la tarea exige analizar su contenido. [Ejemplo funcional](../Examples/ladera/manifest.json)

## Crear tu propia skill de diseño

Una skill es una carpeta con un archivo de texto llamado `SKILL.md`. Describe cómo quieres que el asistente diseñe tus documentos. Puedes guardarla junto a los archivos de tu equipo y cambiarla cuando evolucione vuestra identidad visual.

1. Abre en Codex la carpeta del proyecto donde preparas los documentos. Crea dentro la carpeta `.agents/skills/mi-diseno-dinter/` y guarda en ella un archivo llamado `SKILL.md`.
2. Copia la plantilla y cambia los colores, los radios y las reglas según tu marca. Asegúrate de que el campo `name` coincide con el nombre de la carpeta. Si usas iconos, dale al agente sus archivos PNG o JPEG.
3. Abre un chat nuevo en esa misma carpeta y pide «Usa `$dinter-documents` y `$mi-diseno-dinter` para crear un informe .dint a partir de estos datos». Si utilizas un asistente sin descubrimiento de skills, adjunta el archivo y pídele que siga su contenido. Facilítale también el esquema, un ejemplo y los recursos. [Ubicación de las skills de Codex](https://developers.openai.com/codex/skills)

```markdown
---
name: mi-diseno-dinter
description: Aplica la identidad visual de mi equipo al crear informes Dinter.
---

# Diseño de mis informes

- Usa texto #17352E sobre fondo #F5F6F1 y verde #00634A para las acciones.
- Agrupa los campos por tarea. Aplica borde #D5E0DB de 1 px, radio 14 y
  relleno de 12 px. Coloca los iconos PNG junto a etiquetas breves. Añade
  ayuda visible y una acción para borrar cuando el campo filtre resultados.
- Deja espacio para que los títulos largos se lean también en móvil.
- Si un campo filtra una tabla, comprueba los resultados con un valor conocido
  y vuelve a probar al borrar el campo.
```

Consulta los [controles y estilos del formato](../Spec/ESPECIFICACION.md#campos-de-entrada) y el [manifiesto completo de ejemplo](../Examples/inputs/manifest.es.json). La skill oficial explica cómo empaquetar y validar el resultado.

## Pedirle que lea un .dint

> El archivo adjunto es un Dinter interactivo v1. Si puedes ejecutar la CLI, inspecciónalo en JSON. Usa los datos del manifiesto para explicar las vistas, identificar qué filtros puede aplicar el lector y calcular el total de las filas que cumplen el estado solicitado. Distingue los valores del documento de tus cálculos y señala si necesitas una imagen que no está en el JSON.

Si la plataforma rechaza **.dint** como adjunto o el asistente carece de herramientas de archivos, exporta la representación textual y adjunta **Informe.json**:

~~~sh
dotnet run --project Tool -- inspeccionar ./Informe.dint --json > Informe.json
~~~

Esta salida expone los datos, los bloques, las relaciones y el inventario de recursos. Las imágenes se pueden adjuntar aparte cuando importan para la consulta. Este flujo corresponde al formato **interactivo v1**. Para un documento de página fija v2, usa la [especificación](../Spec/FORMAT.en.md) y un lector compatible con ese modo.

## Registro y reconocimiento

- **Extensión .dint.** Puedes usarla para crear y compartir documentos sin registrar la extensión ni abrir una cuenta. El sistema operativo asocia el archivo con un visor al instalarlo o elegirlo.
- **Tipo MIME.** El proyecto usa **application/vnd.dinter.document** como identificador. Actualmente no figura en el [registro de tipos de medio application de IANA](https://www.iana.org/assignments/media-types/application.csv). Un registro formal ante IANA es un trámite independiente que puede facilitar la interoperabilidad en Internet. [Registro de tipos de medio](https://www.iana.org/form/media-types)
- **Compatibilidad con LLMs.** No hay un registro universal que enseñe un formato nuevo a los asistentes. Cada aplicación decide qué adjuntos acepta y qué herramientas puede ejecutar. Comparte el esquema y un ejemplo con el asistente o integra las operaciones de Dinter en la aplicación que uses.
