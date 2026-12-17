# Dinter 3.1.4

- **Español.** El editor admite más proveedores y servidores compatibles con OpenAI. En Ollama, el tema del encargo o una imagen adjunta ya no imponen una plantilla. Las tres skills incluyen referencias y ejemplos para trabajar sin conexión. Se distribuye el SDK 0.4.3 para .NET, Node.js y Python. El formato de archivo se mantiene.
- **English.** The editor supports more providers and OpenAI-compatible servers. With Ollama, the subject of a request or an attached image no longer dictates a layout. All three skills include offline references and examples. This release includes SDK 0.4.3 for .NET, Node.js and Python. The file format is unchanged.

# Dinter 3.1.3

- **Español.** La aplicación Android se llama Dinter y conserva la firma de las instalaciones existentes. Los enlaces de descarga del repositorio siguen la última versión verificada.
- **English.** The Android app is named Dinter and keeps its existing signing certificate. Repository downloads follow the latest verified release.

# Dinter 3.1.2

- **Español.** Al pedir una corrección sobre un documento interactivo o extenso, el asistente recibe los textos adjuntos y puede identificar los recursos por su nombre, también con Ollama. Abrir o recuperar otro documento descarta el mensaje pendiente. Compartir imágenes requiere volver a dar permiso al cambiar de documento o proveedor.
- **English.** When you request a change to an interactive or long document, the assistant receives attached text and can identify resources by name, including with Ollama. Opening or recovering another document clears the unsent message. Switching documents or providers resets permission to share images.
- **Español.** Corregir una errata dentro de una nota o un enlace conserva el formato. Escribir letras repetidas junto a un enlace ya no lo alarga. Se incluyen el SDK 0.4.2 para .NET, Node.js y Python y las tres skills revisadas. El formato de archivo se mantiene.
- **English.** Correcting a typo within a note or link preserves its formatting. Typing repeated letters next to a link no longer extends it. This release includes SDK 0.4.2 for .NET, Node.js and Python and three revised skills. The file format is unchanged.

# Dinter 3.1.1 · Preview

- **Español.** El lector y el editor abren directamente el ZIP de un agente con un único `.dint` en la raíz. La barra de pestañas sigue visible con un solo documento salvo en modo inmersivo. El asistente puede retomar una petición cuando llega el archivo que faltaba. Se corrigen la herencia de colores y las listas de fuentes locales. El SDK 0.4.1 y las tres skills incluyen las correcciones de validación.
- **English.** The reader and editor open an agent’s ZIP containing a single `.dint` at the root. Tabs stay visible with one document outside focus mode. The assistant can resume a request when you attach a missing file. This release fixes inherited colors and local font lists. SDK 0.4.1 and all three skills include the validation fixes.

- **Español.** El lector exige números JSON en los campos numéricos de los manifiestos de todas las versiones. Algunos archivos antiguos con valores entre comillas dejarán de abrirse. En un bloque de progreso, escribe `"minimum": 0` en lugar de `"minimum": "0"`. El valor `initial` de un campo de entrada sigue siendo texto.
- **English.** The reader now requires JSON numbers in numeric manifest fields in every version. Older files with quoted numbers in those fields may stop opening. In a progress block, use `"minimum": 0` instead of `"minimum": "0"`. An input's `initial` value remains a string.

# Dinter 3.1.0 · Preview

- **Español.** El lector agrupa los controles de lectura, permite despejar la pantalla y muestra el altavoz solo si hay sonido de escena disponible. Puedes abrir notas en el texto y escuchar efectos al llegar a un pasaje. El formato v3 permite recordar páginas visitadas. El asistente admite `/conservar` para proteger pasajes de la petición. El lector pide confirmación para los enlaces web y rechaza extensiones de programas y scripts conocidas. Incluye los 35 ejemplos y el SDK 0.4.0 para .NET, Node.js y Python.
- **English.** The reader groups reading controls, offers focus mode and shows the speaker only when a scene sound is available. Open inline notes and hear optional sounds as you reach a passage. The v3 format can remember visited pages. Use `/preserve` to protect passages in an authoring request. The reader asks before opening web links and rejects known program and script extensions. Includes all 35 examples and SDK 0.4.0 for .NET, Node.js and Python.

# Dinter 3.0.0 · Preview

- **Español.** Crea documentos a partir de una petición breve, datos y medios. Con un proveedor conectado puedes pedir infografías, mapas desplegables y simulaciones, revisar la propuesta y aplicarla al borrador. El formato v3 permite vincular cálculos locales con texto, gráficos y condiciones. El lector conserva preferencias y permite exportar marcadores. Incluye el SDK 0.2.0 y un catálogo de 20 archivos con cuatro nuevos ejemplos bilingües de v3. [Probar Luz de patio](Examples/v3/Cinema-es.dint)
- **English.** Create documents from a short request, data and media. Connect a provider to request infographics, expandable maps and simulations, review the proposal and apply it to a draft. The v3 format links local calculations to text, charts and conditions. The reader remembers preferences and lets you export bookmarks. Includes SDK 0.2.0 and a catalogue of 20 files with four new bilingual v3 examples. [Try Courtyard lights](Examples/v3/Cinema-en.dint)

# Dinter 2.2.0 – 2.2.2 · Preview

- **Español.** La 2.2.0 reúne lector, edición manual y asistencia opcional. La 2.2.1 añade diseño visual, hojas de cálculo y medios locales. La 2.2.2 actualiza AngleSharp y WebView2.
- **English.** 2.2.0 brings reading, manual editing and optional assistance together. 2.2.1 adds visual design, spreadsheets and local media. 2.2.2 updates AngleSharp and WebView2.

# Dinter 2.1.2 – 2.1.7 · Preview

- **Español.** Selección múltiple de documentos e imágenes, distinción entre consultas y solicitudes de creación y ejemplos descargables. La 2.1.7 establece la identidad de firma de Android Preview.
- **English.** Multiple document and image selection, separate handling of questions and creation requests, and downloadable examples. 2.1.7 establishes the Android Preview signing identity.

# Dinter 2.1.1 · Preview

- **Español.** La barra de Dinter incluye **Proveedor de IA** en la lectura y la edición. Si hay una consulta en curso, la configuración se abre al terminar la respuesta.
- **English.** The Dinter toolbar includes **AI provider** while reading and editing. If an AI request is in progress, provider settings open after the response finishes.

# Dinter 2.1.0 · Preview

## Español

- **Windows** incorpora un editor para crear documentos interactivos .dint desde cero con Ollama, OpenAI, Anthropic o Google Gemini. Edita páginas y bloques, prueba las interacciones en la vista previa y guarda un paquete validado.
- La skill de autoría y el esquema se incluyen en el editor. Los archivos HTML y los adjuntos de texto aportan contexto. Puedes insertar imágenes PNG y JPEG y decidir si también quieres enviarlas al modelo.
- El lector, la búsqueda y la importación HTML local funcionan sin proveedor. Si se desconecta durante la edición, el borrador abierto se puede guardar.
- Linux, macOS, Android, iOS y iPadOS incorporan el editor, la conexión a los mismos proveedores y el guardado en el mismo formato interactivo v1.
- El instalador y el ZIP portátil de Windows se generan a partir de la misma compilación e incluyen .NET. La versión de producto se comparte con los demás paquetes.

## English

- **Windows** includes an editor for creating interactive .dint documents from scratch with Ollama, OpenAI, Anthropic or Google Gemini. Edit pages and blocks, try the interactions in preview and save a validated package.
- The authoring skill and schema ship with the editor. HTML and text attachments provide context. Insert PNG and JPEG files and choose whether to send them to the model.
- The reader, search and local HTML importer work without a provider. You can save the current draft if the provider disconnects during editing.
- Linux, macOS, Android, iOS and iPadOS gain the editor, access to the same providers and saving in the same interactive v1 format.
- The Windows installer and portable ZIP come from the same build and include .NET. Product versioning is shared by the other packages.

[Build and verification](docs/release.md) · [Earlier releases](https://github.com/xenano-labs/dinter/releases)
