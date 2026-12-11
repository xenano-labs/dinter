[Read in English](llm.en.md)

# Crear y leer documentos Dinter con un LLM

## Crea desde el editor de Dinter

1. Usa **Proveedor de IA** para conectar un proveedor o elegir un modelo. En Android, el botón **IA** del lector abre la conexión y el chat aparece como una pestaña al conectar. En las aplicaciones de escritorio, abre **Editor con IA** para empezar a escribir.
2. Describe el documento que quieres crear y las acciones que podrá realizar el lector. Por ejemplo, pide un informe con una tabla de producción, un filtro por estado y un total que se recalcule con las filas visibles. Añade el material de partida y pulsa **Enviar**.
3. Prueba el documento en **Vista previa**. En Android, pulsa **Ver resultado** en el chat y abre **Contenido** desde el menú **⋮** si quieres editar el borrador. Pulsa **Guardar .dint** para validarlo y empaquetarlo.

### Conexión y adjuntos

Usa **Proveedor de IA** para conectarte o alternar entre Ollama, OpenAI, Anthropic y Google Gemini conservando el borrador y los adjuntos. **Automático** elige un modelo del catálogo del proveedor. **Actualizar modelos** muestra los modelos de autoría disponibles para tu cuenta o los modelos locales instalados en Ollama.

Para OpenAI, Anthropic y Google Gemini, introduce una clave de API en el diálogo de conexión. Tras conectar, Dinter la guarda localmente en el Administrador de credenciales de Windows, el llavero de Apple, el almacenamiento protegido por Android Keystore o Secret Service en Linux. En Linux, el llavero del escritorio debe estar disponible. Deja el campo en blanco para reutilizarla o pulsa **Olvidar clave** para borrarla. La conexión solo consulta el catálogo y la información del modelo.

En Linux, macOS, Android, iOS y iPadOS, también puedes indicar la dirección HTTPS de un servidor Ollama de confianza en otro equipo. El catálogo muestra los modelos instalados en ese servidor.

- **Adjuntar archivos** muestra todos los archivos en el selector. Dinter lee localmente el texto de PDF, Word (.docx), Excel (.xlsx y .xls), PowerPoint (.pptx), HTML, TXT, Markdown, CSV, TSV, JSON, XML, YAML y archivos de registro. Para PDF escaneados, aplica OCR primero. Guarda los archivos de Word antiguos (.doc) como .docx o PDF.
- **Adjuntar imágenes** añade archivos PNG y JPEG locales. Puedes insertarlos en el `.dint` para verlos sin conexión o marcar **Enviar imágenes adjuntas al modelo** si quieres que los analice un modelo con visión. Si el sistema admite arrastrar archivos entre aplicaciones, puedes soltar documentos e imágenes juntos en el chat.

Al pulsar **Enviar**, Dinter comparte con el proveedor elegido la petición, la skill, el esquema y el contexto del documento, incluido el texto extraído de los adjuntos.

### Reutiliza contenido HTML

Si ya tienes contenido en HTML, puedes abrirlo en el editor y pulsar **Enviar** para usar la petición de conversión prellenada. Los enlaces a encabezados y secciones compatibles se convierten en enlaces a páginas de Dinter. Si la respuesta pierde páginas, destinos de enlaces internos o externos, o recursos, el editor conserva el borrador importado. Puedes guardarlo o pedir un cambio más concreto. [Descargar el ejemplo HTML](https://github.com/xenano-labs/dinter/releases/download/dinter-2.1.5-preview/guia.html)

## Crea un .dint con un asistente externo

Adjunta los archivos que quieres usar y describe qué debe poder hacer el destinatario. Pueden ser imágenes, datos, un PDF, un documento de Word, una hoja de Excel, una presentación de PowerPoint o un script como referencia. El asistente debe poder leer esos archivos, generar un archivo binario y entregártelo.

> Crea `Informe.dint` con los archivos adjuntos. Usa la hoja de datos para una tabla ordenable, un filtro por estado y un total que se recalcule con las filas visibles. Resume el PDF en una vista de contexto e incluye la imagen de portada. Conserva los valores y las unidades del origen. Prepara los recursos, genera y valida el archivo y devuélvemelo listo para abrir en Dinter.

Si el asistente necesita instrucciones sobre el formato, comparte la [especificación pública](../Spec/ESPECIFICACION.md), el [esquema v1](../Spec/manifest.schema.json) o el [ejemplo completo](../Examples/ladera/manifest.json). La [skill dinter-documents](../.agents/skills/dinter-documents/SKILL.md) reúne las instrucciones para crear el documento de principio a fin, incluido el estilo, el empaquetado y la validación. Puedes activarla en un asistente que admita skills o adjuntar el archivo `SKILL.md` como instrucciones.

### Qué es `manifest.json`

Es la descripción estructurada que el visor lee dentro del documento. Define las páginas, los datos, los filtros, los cálculos y las referencias a recursos como las imágenes. El asistente lo genera a partir de tu petición y de tus archivos. Luego lo empaqueta junto con los recursos y te entrega un único `.dint`. Tu parte es escribir la petición y adjuntar los archivos de origen.

El asistente puede usar cualquier empaquetador que implemente la especificación, incluida una implementación propia. La CLI de Dinter es una opción. Si tu asistente solo puede responder con texto o no puede entregar archivos binarios, usa uno que sí pueda para recibir el `.dint` terminado.

## Crea un documento interactivo a partir de un PDF

Adjunta el PDF y los datos originales que tengas. Indica qué quieres que el lector pueda buscar, filtrar o comparar. Pide al asistente que convierta las secciones del PDF en vistas navegables y extraiga los valores en tablas estructuradas. Para un PDF escaneado, usa un asistente capaz de reconocer su texto. Pídele que compruebe los valores y las unidades con el original antes de entregar el `.dint`.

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

> El archivo adjunto es un Dinter interactivo v1. Si tienes un lector compatible, usa su contenido directamente. También puedes analizar el JSON extraído del documento. Usa los datos del manifiesto para explicar las vistas, identificar qué filtros puede aplicar el lector y calcular el total de las filas que cumplen el estado solicitado. Distingue los valores del documento de tus cálculos y señala si necesitas una imagen que no está en el JSON.

Si el asistente solo admite texto, puedes adjuntar **Informe.json**, extraído con cualquier herramienta compatible. La CLI de Dinter es una opción.

~~~sh
dotnet run --project Tool -- inspeccionar ./Informe.dint --json > Informe.json
~~~

Esta salida expone los datos, los bloques, las relaciones y el inventario de recursos. Las imágenes se pueden adjuntar aparte cuando importan para la consulta.

## Creación para integraciones

Si automatizas la creación con un programa, el [esquema v1](../Spec/manifest.schema.json) define el manifiesto y la [especificación](../Spec/ESPECIFICACION.md) describe cómo empaquetarlo junto con los recursos. Puedes usar tu propio empaquetador. Si prefieres la CLI de Dinter, con el SDK de .NET instalado ejecuta estos comandos desde la raíz del repositorio. Usa un nombre de salida nuevo y valida el archivo después de empaquetarlo correctamente.

~~~sh
dotnet run --project Tool -- empaquetar ./manifest.json ./Informe.dint
dotnet run --project Tool -- validar ./Informe.dint
~~~

## Registro y reconocimiento

- **Extensión .dint.** Puedes usarla para crear y compartir documentos sin registrar la extensión ni abrir una cuenta. El sistema operativo asocia el archivo con un visor al instalarlo o elegirlo.
- **Tipo MIME.** El proyecto usa **application/vnd.dinter.document** como identificador. Actualmente no figura en el [registro de tipos de medio application de IANA](https://www.iana.org/assignments/media-types/application.csv). Un registro formal ante IANA es un trámite independiente que puede facilitar la interoperabilidad en Internet. [Registro de tipos de medio](https://www.iana.org/form/media-types)
- **Compatibilidad con LLMs.** No hay un registro universal que enseñe un formato nuevo a los asistentes. Cada aplicación decide qué adjuntos acepta y qué herramientas puede ejecutar. Comparte el esquema y un ejemplo con el asistente o integra las operaciones de Dinter en la aplicación que uses.
