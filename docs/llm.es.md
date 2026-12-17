[Read in English](llm.en.md)

# Crear y leer documentos Dinter con un LLM

## Crea desde el editor de Dinter

1. Abre **Editor** y configura **Proveedor de IA** si aún no tienes un modelo conectado. En Android encontrarás esa opción en **⋮**. Una vez conectado, abre **Asistente de autoría** en escritorio o **IA** en Android.
2. Pide el documento en lenguaje natural. Puedes escribir «Crea un .dint para presentar estos datos» y pegar el texto o los datos en el mensaje. Adjunta imágenes, documentos u otros materiales si los tienes. El asistente propone la estructura y los controles según el contenido y el objetivo. Pulsa **Enviar**.
3. Usa **Ver propuesta** antes de aplicarla al borrador. Puedes seguir editando mientras llega la respuesta. Si has cambiado el borrador desde el envío, pide otra propuesta para conservar tus cambios. Pulsa **Guardar .dint** para validar y empaquetar el resultado.

### Conserva, adapta o crea

Indica al agente qué pasajes conservar, qué puede reorganizar y dónde puede inventar. En Dinter 3.1, empieza la petición con `/conservar` para proteger el texto de los adjuntos. Con un archivo de texto sin marcas se protege todo. Dentro de un guion, delimita cada pasaje protegido con `[[literal]]` y `[[/literal]]`. Las acotaciones exteriores quedan disponibles como contexto. Si solo tienes un mensaje, escribe la petición en la primera línea y el original en las siguientes.

> /conservar Usa mi guion. Coloca la fotografía en la entrada y el vídeo junto a las instrucciones de montaje.

El editor pide al agente referencias ordenadas y coloca localmente el texto original en la propuesta. Solo comprueba y sustituye referencias en bloques de texto. Usa un bloque por referencia. Si faltan, se repiten o están desordenadas, rechaza la propuesta. El proveedor sigue recibiendo el texto. La protección cubre los pasajes de esa petición tal como se extrajeron, sin garantizar la maquetación ni el OCR. Para un original largo, prepara cada parte en un documento nuevo y reúne el material revisado manualmente. Solo puedes repetir /conservar si el borrador carece de interacciones live y su tamaño serializado ocupa como máximo la mitad del límite de contexto. Revisa las aportaciones nuevas antes de guardar. La protección no bloquea cambios posteriores.

El altavoz aparece solo si la página actual ofrece un sonido de escena. Puedes añadir una nota local con «note» en un fragmento de texto y activar un sonido al alcanzar un pasaje con «soundAt». La memoria de visitas se guarda entre sesiones si eliges recordar las respuestas. [Skill de dirección creativa](../Skills/dinter-direccion-creativa.zip?raw=1)

### Atajos opcionales

Con un proveedor conectado puedes usar `/infographic` para un resumen visual, `/mindmap` para un mapa de temas desplegables o `/interactive` para una simulación. También puedes describir el resultado con tus palabras.

[Descargar las skills para agentes externos](../Skills/README.es.md)

### Proveedores

En **Proveedor de IA**, selecciona el servicio y pulsa **Actualizar modelos**. Elige un modelo o deja **Automático** para usar el primero compatible del catálogo. **Conectar** consulta el catálogo sin generar contenido. Algunos catálogos son públicos. Solo la primera petición de autoría confirma si tu cuenta tiene acceso al modelo.

| Conexión | Qué debes indicar |
|---|---|
| Ollama | Dirección del servidor local, normalmente `http://127.0.0.1:11434` |
| OpenAI, Anthropic, Google Gemini | Clave de API de tu proveedor |
| OpenRouter, DeepSeek, Mistral AI, Kimi, Groq, xAI, OpenCode Console | Clave del servicio elegido. OpenCode Console da acceso al catálogo de inferencia de OpenCode |
| [Qwen](https://www.alibabacloud.com/help/en/model-studio/compatibility-of-openai-with-dashscope) | Clave y URL base HTTPS de Model Studio, con el espacio de trabajo, la región y el sufijo `/compatible-mode/v1` |
| [LM Studio](https://lmstudio.ai/docs/developer/openai-compat) | Inicia el servidor en `http://127.0.0.1:1234/v1`. Añade la clave si la exige |
| Compatible · Chat Completions o Responses | URL base de confianza, por ejemplo `https://servidor.example/v1`, y clave si la exige. Para probar Ollama en este equipo usa `http://127.0.0.1:11434/v1` |

Las cuatro primeras opciones de Dinter 3.1.3 son Ollama, OpenAI, Anthropic y Google Gemini. Las demás requieren una compilación con los nuevos perfiles.

Las API compatibles deben ofrecer `GET models` y `POST chat/completions` o `POST responses` bajo la ruta base. No incluyas esas operaciones, credenciales ni parámetros en la URL. Usa HTTPS excepto en el propio dispositivo. En el móvil, `127.0.0.1` designa el teléfono. Utiliza solo servidores de confianza y comprueba el destino antes de compartir material.

Dinter recuerda las claves de los servicios con dirección fija en el Administrador de credenciales de Windows, el llavero de Apple, Android Keystore o Secret Service en Linux. Deja el campo en blanco para reutilizar la clave o pulsa **Olvidar clave** para borrarla. LM Studio, Qwen y las conexiones personalizadas duran solo esta sesión. El editor no reutiliza una clave guardada al introducir otra dirección.

En los perfiles compatibles, los límites de contexto y salida aparecen cuando el catálogo los anuncia. Dinter ofrece enviar imágenes solo cuando detecta esa capacidad. Solicita el modo JSON si el catálogo indica que lo admite. El editor valida la propuesta antes de aplicarla. Elige otro modelo si la respuesta queda truncada o incompleta.

En Linux, macOS, Android, iOS y iPadOS, también puedes indicar la dirección HTTPS de un servidor Ollama de confianza en otro equipo. El catálogo muestra los modelos instalados en ese servidor.

- **Adjuntar archivos** admite audio WAV PCM y vídeo MP4 como recursos para incluir en el documento. Dinter comparte con el proveedor sus nombres y referencias, y conserva los archivos para empaquetarlos localmente. También lee localmente el texto de PDF, Word (.docx), Excel (.xlsx y .xls), PowerPoint (.pptx), HTML, TXT, Markdown, CSV, TSV, JSON, XML, YAML y archivos de registro. Para PDF escaneados, aplica OCR primero. Guarda los archivos de Word antiguos (.doc) como .docx o PDF.
- **Adjuntar imágenes** añade archivos PNG y JPEG locales. Puedes insertarlos en el `.dint` para verlos sin conexión o marcar **Enviar imágenes adjuntas al modelo** si quieres que los analice un modelo con visión. Si el sistema admite arrastrar archivos entre aplicaciones, puedes soltar documentos e imágenes juntos en el chat.

Al pulsar **Enviar**, Dinter comparte con el proveedor elegido la petición, la skill, el esquema y el contexto del documento, incluido el texto extraído de los adjuntos.

### Reutiliza contenido HTML

Si ya tienes contenido en HTML, puedes abrirlo en el editor y pulsar **Enviar** para usar la petición de conversión prellenada. Los enlaces a encabezados y secciones compatibles se convierten en enlaces a páginas de Dinter. Si la respuesta pierde páginas, destinos de enlaces internos o externos, o recursos, el editor conserva el borrador importado. Puedes guardarlo o pedir un cambio más concreto. [Descargar el ejemplo HTML](../Examples/authoring/guia.html?raw=1)

## Crea un .dint con un asistente externo

Puedes partir directamente de lo que escribas en el mensaje. Añade imágenes, vídeo, sonido o documentos si forman parte del contenido. Indica el objetivo cuando importe, y deja que el asistente elija cómo presentarlo según la skill. El asistente debe poder acceder al material que utilice, generar el archivo binario y entregártelo.

> Crea un .dint para presentar la producción del trimestre. Norte: 120 MWh, en servicio. Sur: 90 MWh, en revisión. Este: 70 MWh, en servicio. Usa la foto de la instalación que te adjunto.

Comparte la especificación, el esquema v1, v2 y v3 o un ejemplo como referencia de formato. La skill dinter-documents incluye instrucciones de estilo, empaquetado y validación. Puedes activarla en un asistente que admita skills o adjuntar el archivo `SKILL.md`. [Especificación](../Spec/ESPECIFICACION.md) · [Esquema](../Spec/manifest.schema.json) · [Ejemplos](../Examples/README.es.md) · [Skill dinter-documents](../.agents/skills/dinter-documents/SKILL.md)

### Qué es `manifest.json`

Es la descripción estructurada que el visor lee dentro del documento. Define las páginas, los datos, los filtros, los cálculos y las referencias a recursos como las imágenes. El asistente lo genera a partir de tu petición y de tus archivos. Luego lo empaqueta junto con los recursos y te entrega un único `.dint`. Tu parte es escribir la petición y adjuntar los archivos de origen.

El asistente puede usar cualquier empaquetador que implemente la especificación, incluida una implementación propia. La CLI de Dinter es una opción. Si tu asistente solo puede responder con texto o no puede entregar archivos binarios, usa uno que sí pueda para recibir el `.dint` terminado.

## Crea un documento interactivo a partir de un PDF

Adjunta el PDF y pide «Convierte este informe en un .dint». Si tienes un público u objetivo concreto, indícalo. La skill guía al asistente para decidir la estructura de lectura, conservar las condiciones y referencias relevantes y verificar los valores. Para un PDF escaneado, usa un asistente capaz de reconocer su texto.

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

Para automatizar la creación desde C#, Node.js o Python, consulta los [ejemplos del SDK](../Sdk/README.es.md). El esquema define los manifiestos v1, v2 y v3 y la especificación describe cómo empaquetarlos con los recursos. Para usar la CLI de Dinter, instala el SDK de .NET y ejecuta estos comandos desde la raíz del repositorio. Usa un nombre de salida nuevo y valida el archivo después de empaquetarlo. [Esquema](../Spec/manifest.schema.json) · [Especificación](../Spec/ESPECIFICACION.md)

~~~sh
dotnet run --project Tool -- empaquetar ./manifest.json ./Informe.dint
dotnet run --project Tool -- validar ./Informe.dint
~~~

## Registro y reconocimiento

- **Extensión .dint.** Puedes usarla para crear y compartir documentos sin registrar la extensión ni abrir una cuenta. El sistema operativo asocia el archivo con un visor al instalarlo o elegirlo.
- **Tipo MIME.** El proyecto usa **application/vnd.dinter.document** como identificador. Actualmente no figura en el [registro de tipos de medio application de IANA](https://www.iana.org/assignments/media-types/application.csv). Un registro formal ante IANA es un trámite independiente que puede facilitar la interoperabilidad en Internet. [Registro de tipos de medio](https://www.iana.org/form/media-types)
- **Compatibilidad con LLMs.** No hay un registro universal que enseñe un formato nuevo a los asistentes. Cada aplicación decide qué adjuntos acepta y qué herramientas puede ejecutar. Comparte el esquema y un ejemplo con el asistente o integra las operaciones de Dinter en la aplicación que uses.
