[Read in English](llm.en.md)

# Crear y leer documentos Dinter con un LLM

Dinter está pensado para que un asistente o un programa **genere el documento directamente a partir de datos**. Por eso el flujo de trabajo usa un manifiesto JSON y recursos locales, sin un editor dedicado. El esquema define qué contienen las vistas y cómo funcionan los controles. El empaquetador valida y crea el archivo. El visor lee ese archivo y ejecuta sus controles nativos sin conexión.

## Darle a un asistente lo que necesita

Para crear un documento, adjunta el [esquema JSON v1](../Spec/manifest.schema.json), un [manifiesto de ejemplo](../Examples/ladera/manifest.json) y los datos e imágenes de tu informe. Si el asistente puede consultar URLs, puedes compartir [el índice de integración](../llms.txt). Si dispone de herramientas para ejecutar comandos, dale acceso al empaquetador Dinter. La extensión y el índice ayudan a identificar el formato, pero el asistente necesita poder acceder al archivo o recibir una representación que pueda leer.

Para una integración propia, ofrece estas tres operaciones. La CLI acepta los nombres en español y en inglés.

| Operación | Entrada | Salida |
|---|---|---|
| **empaquetar / pack** | Manifiesto JSON y recursos locales junto a él | Archivo .dinter |
| **validar / validate** | Archivo .dinter | Resultado de la comprobación |
| **inspeccionar / inspect --json** | Archivo .dinter interactivo v1 | JSON con el manifiesto y el inventario de recursos |

## Pedirle que cree un .dinter

> Crea un documento interactivo Dinter v1 con los datos adjuntos. Usa el esquema y el manifiesto de ejemplo. Organiza el informe en Portada, Producción y Criterios. Añade un filtro por estado, una tabla ordenable y un total que se recalcule con las filas visibles. Conserva los números y las unidades del origen. Si puedes ejecutar la CLI, empaqueta y valida el resultado y adjunta Informe.dinter. Si tu entorno solo permite texto, entrega el manifiesto JSON y la lista de recursos locales necesarios.

Si el asistente devuelve **manifest.json** y recursos, colócalos en la misma carpeta respetando las rutas indicadas, como **recursos/portada.png**. Elige un nombre de salida nuevo. Con el SDK de .NET instalado, ejecuta el comando desde el repositorio en Bash o PowerShell 7 o posterior.

~~~sh
dotnet run --project Tool -- empaquetar ./manifest.json ./Informe.dinter && dotnet run --project Tool -- validar ./Informe.dinter
~~~

El operador `&&` ejecuta la validación solo si se completa el empaquetado. En Windows PowerShell 5.1, ejecuta los comandos por separado y valida solo si el empaquetador indica que ha creado el archivo. El empaquetador trabaja a partir de JSON válido y los recursos referenciados. Una respuesta en texto o un HTML al que se le cambia el nombre no produce un paquete válido.

## Añadir imágenes y vídeo

> Usa el PNG o JPEG adjunto como ilustración de portada. Añade una descripción breve y empaqueta la imagen para que se pueda ver sin conexión. En Criterios, añade un bloque de vídeo con la URL HTTPS directa al MP4 que te he dado y un título descriptivo. Mantén legibles el texto y los datos sin conexión.

Usa un bloque `image` con una ruta relativa al manifiesto y una descripción. El empaquetador incluye el PNG o JPEG referenciado. Para el vídeo, usa un bloque `video` con un título y una URL HTTPS directa sin información de usuario (nombre de usuario o contraseña). La ruta de la URL debe terminar en `.mp4`. Para una página de vídeo como YouTube, usa un bloque `link`.

```json
[
  { "type": "image", "resource": "recursos/ladera.png", "text": "Ilustración de la planta solar" },
  { "type": "video", "title": "Vista de la planta solar", "url": "https://example.com/solar.mp4" }
]
```

El `.dinter` guarda la URL del vídeo. Con conexión, Windows y Android pueden reproducirlo dentro del documento. Los archivos MP4 directos de más de 128 MiB pueden pasar la validación del paquete, pero el visor de Windows los rechaza al intentar reproducirlos. Linux, macOS y iOS ofrecen un enlace externo. Al inspeccionar el documento para un asistente, el JSON devuelve el inventario de recursos y la URL del vídeo. Facilítale también los archivos multimedia si la tarea exige analizar su contenido. [Ejemplo funcional](../Examples/ladera/manifest.json)

## Pedirle que lea un .dinter

> El archivo adjunto es un Dinter interactivo v1. Si puedes ejecutar la CLI, inspecciónalo en JSON. Usa los datos del manifiesto para explicar las vistas, identificar qué filtros puede aplicar el lector y calcular el total de las filas que cumplen el estado solicitado. Distingue los valores del documento de tus cálculos y señala si necesitas una imagen que no está en el JSON.

Si la plataforma rechaza **.dinter** como adjunto o el asistente carece de herramientas de archivos, exporta la representación textual y adjunta **Informe.json**:

~~~sh
dotnet run --project Tool -- inspeccionar ./Informe.dinter --json > Informe.json
~~~

Esta salida expone los datos, los bloques, las relaciones y el inventario de recursos. Las imágenes se pueden adjuntar aparte cuando importan para la consulta. Este flujo corresponde al formato **interactivo v1**. Para un documento de página fija v2, usa la [especificación](../Spec/FORMAT.en.md) y un lector compatible con ese modo.

## Registro y reconocimiento

- **Extensión .dinter.** Puedes usarla para crear y compartir documentos sin registrar la extensión ni abrir una cuenta. El sistema operativo asocia el archivo con un visor al instalarlo o elegirlo.
- **Tipo MIME.** El proyecto usa **application/vnd.dinter.document** como identificador. Actualmente no figura en el [registro de tipos de medio application de IANA](https://www.iana.org/assignments/media-types/application.csv). Un registro formal ante IANA es un trámite independiente que puede facilitar la interoperabilidad en Internet. [Registro de tipos de medio](https://www.iana.org/form/media-types)
- **Compatibilidad con LLMs.** No hay un registro universal que enseñe un formato nuevo a los asistentes. Cada aplicación decide qué adjuntos acepta y qué herramientas puede ejecutar. Comparte el esquema y un ejemplo con el asistente o integra las operaciones de Dinter en la aplicación que uses.
