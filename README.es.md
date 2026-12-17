# Dinter

<img src="Viewer/Assets/Dinter.svg" width="72" height="72" alt="Logo de Dinter">

[Read in English](README.md)

## Imagina un documento que pueda hacer algo más que dejarse leer.

Crea historias que se puedan explorar, lecciones que respondan al alumno, manuales que guíen, catálogos que se adapten e informes que permitan experimentar.

Combina palabras, imágenes, sonido, vídeo, datos e interacción. Describe lo que imaginas y deja que tu agente te ayude a darle forma.

Compártelo todo en un único archivo. Ábrelo, explóralo y consérvalo, incluso sin conexión.

**Tu imaginación pone el límite.**

Para abrir un archivo `.dint` necesitas Dinter. Una vez instalado, puedes leer e interactuar sin cuenta, servidor ni proveedor de IA. Los enlaces a contenido externo sí requieren conexión.

### Lectura sin scripts

Un `.dint` describe el contenido y las interacciones. Dinter interpreta reglas y cálculos acotados, sin ejecutar scripts, macros ni programas incluidos por el autor. Valida la estructura y limita el tamaño de los recursos. Puedes explorar el contenido incrustado sin conexión.

Los enlaces externos y el vídeo alojado en internet pueden contactar con terceros. Dinter muestra el destino antes de abrir un enlace web y bloquea enlaces directos a extensiones habituales de programas y scripts. Una web puede redirigirte o servir una descarga distinta. Abre solo destinos de confianza. [Más sobre seguridad](SECURITY.md#comunicar-un-problema-de-seguridad)

## Descargar Dinter

| Plataforma | Descarga |
|---|---|
| Windows x64 | [Instalador EXE][windows] · [ZIP portátil][portable] |
| Linux basado en Debian | [DEB amd64][amd64] · [DEB arm64][arm64] |
| Android 8 o posterior de 64 bits | [APK de Dinter][android] |

El APK actualiza Dinter desde la versión 2.1.7 y se instala por separado de la beta. Las versiones para macOS, iOS y iPadOS siguen en desarrollo.

[Notas de la versión][release] · [Sumas SHA-256][checksums] · [Guía de compilación](docs/release.md)

**[Novedades](CHANGELOG.md)** · El asistente tiene en cuenta los adjuntos al corregir documentos interactivos o extensos. El editor conserva las notas y los enlaces al corregir erratas. Si cambias de documento o proveedor, vuelves a decidir si compartes imágenes.

## ¿Qué te gustaría crear?

**Describe lo que imaginas y aporta los materiales que quieras utilizar.** Con una petición breve puedes dejar las decisiones de diseño al agente. Si sabes cómo quieres que se lea, dale instrucciones precisas. Una [skill](Skills/README.es.md) reúne criterios y ejemplos que puedes adaptar, compartir o escribir tú mismo.

| Lo que le pides al agente | Lo que puedes abrir |
|---|---|
| «Te paso mi manuscrito. Respeta cada palabra. Quiero oír el piano cuando lo oiga Elena, pero que la historia también funcione en silencio». | [Las cosas que dejamos encendidas · novela breve][encendidas]. Once capítulos, notas al margen y sonido opcional. Requiere Dinter 3.1 o posterior. |
| «Escribe un misterio en una estación. Que las pistas que descubra cambien el desenlace». | [El último pasajero de las 23:17 · aventura][passenger]. Tres finales posibles. |
| «Con este presupuesto, prepara una presentación para el ayuntamiento. Quiero poder cambiar la asistencia durante la reunión». | [La biblioteca sale a la plaza · presentación][plaza]. Pasa de 18 a 12 visitas por viernes y verás cómo el coste por visita sube de 4 € a 6 €. |
| «Convierte mis apuntes en una clase. Quiero que antes de darles la respuesta puedan experimentar». | [Viaje al sistema solar · lección][solar]. Explora ocho planetas, calcula cuánto tarda la luz y comprueba tus respuestas. |

Son ejemplos de encargos que puedes adaptar. La novela se maquetó y empaquetó mediante un script a partir del manuscrito. La frase de la tabla ilustra el resultado buscado. El autor elige qué conservar, qué puede inventar el agente y qué archivos puede usar. El resultado depende del material disponible y de las funciones del lector y del agente. Puedes leer el documento terminado sin volver a llamar al agente.

**En el lector**, abre el índice con **☰**, ajusta la lectura con **Aa** y busca marcadores, exportación y privacidad en **···**. En escritorio, **F11** oculta los controles y **Esc** permite volver. En la novela, las palabras subrayadas abren notas sin cambiar de página. El altavoz aparece solo en páginas con sonidos de escena disponibles. Actívalo para escuchar los ambientes.

## Seis formas de explorar un documento

Pulsa una imagen para descargar el ejemplo en español. Abre el archivo en Dinter 3.

| Ficción | Educación |
|---|---|
| [![El último pasajero de las 23:17](docs/screenshots/collection/Passenger-es.png)][passenger]<br>**[El último pasajero de las 23:17 · .dint][passenger]**<br>Escucha el andén, busca dos pistas y descubre tres finales posibles. | [![Viaje al sistema solar](docs/screenshots/collection/Solar-es.png)][solar]<br>**[Viaje al sistema solar · .dint][solar]**<br>Explora ocho planetas, mide el viaje de la luz y comprueba tus respuestas. |
| **Cocina** | **Manual de instrucciones** |
| [![La cocina de mi abuela](docs/screenshots/collection/Kitchen-es.png)][kitchen]<br>**[La cocina de mi abuela · .dint][kitchen]**<br>Elige los platos y los comensales para obtener tu lista de la compra. | [![Dentro de la máquina](docs/screenshots/collection/Machine-es.png)][machine]<br>**[Dentro de la máquina · .dint][machine]**<br>Explora el plano de una caja de música y escucha la melodía de prueba. |
| **Catálogo** | **Comparativa** |
| [![Habitar · Colección Duna](docs/screenshots/collection/Habitat-es.png)][habitat]<br>**[Habitar · Colección Duna · .dint][habitat]**<br>Mide tu salón, configura el sofá y comprueba si cabe y cuánto cuesta. | [![Mirador de Lúmina](docs/screenshots/insurance-es.png)][insurance]<br>**[Mirador de Lúmina · .dint][insurance]**<br>Simula un siniestro y compara cuatro ofertas ficticias para una obra. |

[Cómo se hicieron y qué probar en cada uno](Examples/collection/README.es.md) · [SHA-256](Examples/SHA256SUMS.txt)

## De tus ideas y tus archivos a un documento interactivo

**Puedes empezar con una página en blanco o con años de trabajo.** Adjunta tus originales y cuéntale al agente qué quieres que pueda hacer el lector. Si ya tienes un guion, decide qué debe **conservar** palabra por palabra, qué puede **adaptar** y dónde tiene libertad para **crear**.

### Dirige tu propia obra

> **Escena 4 · Cocina, al anochecer.** Respeta los diálogos de mi manuscrito. Cuando Elena abra el cajón, reproduce una vez la grabación adjunta si el lector ha activado el sonido. Coloca la fotografía después de la última frase. El capítulo siguiente se lee en silencio.

### Especifica el diseño y afina el resultado

> Convierte esta hoja de cálculo y mis fotografías en un informe anual. Quiero una portada de fondo rojo oscuro con texto blanco. En pantalla ancha, coloca las cifras a la izquierda y el comentario a la derecha. En el móvil, ponlos uno debajo del otro.

Revisa la propuesta y pide un cambio concreto, por ejemplo «Conserva la portada y las cifras. Acorta solo el comentario». También puedes ajustar el diseño y la redacción en el editor, probar el resultado y guardar tu versión.

Si trabajas así a menudo, [crea tu propia skill](Skills/README.es.md) con tus criterios editoriales y ejemplos. Úsala con un agente que admita skills o pega tus instrucciones en el chat.

### Transforma materiales que ya tienes

> Con estas cuatro ofertas en PDF y mi hoja de cálculo, crea una comparativa. Déjame cambiar el importe del siniestro, ver las diferencias y consultar la página que respalda cada condición.

> Reúne las recetas de mi abuela, sus fotos y las grabaciones de su voz. Conserva sus palabras. Al cambiar el número de comensales, ajusta las cantidades y la lista de la compra.

> Usa mis diapositivas y el vídeo del experimento para preparar una lección. Deja que el alumno haga una predicción antes de ver el resultado y explícale cada respuesta.

### O empieza con una frase

> Inventa un misterio en una estación. Quiero que las pistas que encuentre el lector cambien el final.

El asistente de Dinter puede extraer texto de PDF con texto seleccionable, Word (.docx), PowerPoint (.pptx), Excel, HTML, Markdown, TXT y CSV, entre otros formatos. Puedes incorporar imágenes PNG y JPEG, audio WAV PCM y vídeo MP4. [Formatos admitidos, límites y qué recibe el proveedor](docs/llm.es.md)

### Desde el editor

En **Proveedor de IA** puedes conectar Ollama, OpenAI, Anthropic o Google Gemini. Revisa la propuesta del asistente, edítala y guarda el `.dint` desde Dinter.

**En la compilación de desarrollo** · La [guía de conexión](docs/llm.es.md#proveedores) incluye LM Studio, OpenRouter, DeepSeek, Mistral AI, Qwen, Kimi, Groq, xAI, OpenCode Console y servidores compatibles con OpenAI mediante Chat Completions o Responses.

### Con tu agente favorito

¿Ya usas **Codex, OpenCode, Claude Code, OpenClaw o Hermes Agent**? [Instala una skill en tu agente](Skills/README.es.md#instalacion) y trabaja en la carpeta de tus materiales. Puedes abrir y retocar el resultado en el editor sin configurar otro proveedor.

Elige una skill, comparte tus materiales y pide el documento. El ZIP de cada skill incluye el empaquetador de Python y el esquema. El agente necesita poder ejecutar el empaquetador y entregar archivos.

> Con estos materiales, crea y comprueba el documento. Adjunta el `.dint`. Si el chat bloquea esa extensión, entrégame directamente un ZIP con el `.dint` dentro.

Si el agente te entrega un ZIP con un único `.dint` en la raíz, selecciónalo en **Abrir documento**. Dinter lo abre sin descomprimirlo en el disco.

- [Dirección creativa](https://github.com/xenano-labs/dinter/releases/latest/download/dinter-direccion-creativa.zip) para dar forma a tus originales, acotaciones y medios.
- [Autoría general](https://github.com/xenano-labs/dinter/releases/latest/download/dinter-documents.zip) para crear o revisar cualquier documento.
- [Relatos interactivos](https://github.com/xenano-labs/dinter/releases/latest/download/dinter-relatos.zip) para lectura continua, ficción enriquecida o aventuras con decisiones.

[Cómo usar, adaptar y compartir skills](Skills/README.es.md) · [Guía para agentes](.agents/skills/dinter-documents/SKILL.md)

**Conserva tus palabras.** En el asistente de Dinter, empieza con `/conservar` para proteger el texto de un adjunto en esa petición. En un guion, delimita cada pasaje que deba quedar intacto con `[[literal]]` y `[[/literal]]`. El proveedor recibe el texto extraído. [Cómo se protege el original](docs/llm.es.md)

### Con el asistente de Dinter

1. **Comparte tus materiales o tu idea.** Abre **Editor**. La primera vez configura **Proveedor de IA** (en Android, dentro de **⋮**). Al conectarte aparece **Asistente de autoría** en escritorio o **IA** en Android. Escribe tu petición, revisa los adjuntos y pulsa **Enviar**.
2. **Explora la propuesta.** Pulsa **Ver propuesta**. Prueba las decisiones, pide cambios y elige **Aplicar propuesta** cuando quieras incorporarla al borrador.
3. **Dale tu toque.** Ajusta el texto y el diseño en el lienzo. Usa **Vista previa** para recorrer el documento como lo hará tu lector.
4. **Compártelo.** Revisa los avisos y pulsa **Guardar .dint** (**Guardar** en Android). Para escuchar audio o ver vídeo sin conexión, incrusta los archivos WAV o MP4.

### Con el editor visual

También puedes empezar en blanco, abrir un ejemplo o continuar tu borrador sin configurar IA. Elige un bloque, edita sus propiedades y prueba el resultado. Puedes alternar entre edición manual y asistida en el mismo borrador.

[Guía de edición](docs/edicion.es.md) · [Proveedores, adjuntos y privacidad](docs/llm.es.md)

## Ejemplos para explorar

| Documento | Qué puedes probar |
|---|---|
| [Mirador de Lúmina][insurance] | Compara cuatro seguros, simula nueve tipos de siniestro y comprueba los plazos. |
| [Luz de patio][cinema] | Cambia la asistencia y el precio para cubrir los gastos de la sesión. |
| [Envíos][decision] | Prueba 40 envíos y un plazo de 3 días. Compara las rutas de 90 y 110 €. |
| [Equipos de campo][catalog] | Exige 15 horas de autonomía y comprueba por qué ningún equipo cumple el requisito. |
| [Energía solar][lesson] | Resuelve el ejercicio y comprueba la respuesta con el valor 36. |
| [Plazos de entrega][plazos] | Compara dos de las tres opciones y consulta la diferencia en días. |
| [Ladera Solar · .dint][ladera] | Filtra sectores, compara filas y escucha el audio incluido. |
| [Marea Norte · .dint][marea] · [PDF equivalente][marea-pdf] | Explora 27 coberturas de obra y compáralas. |
| [Campos interactivos · .dint][inputs] | Prueba campos tipados y filtros con iconos y ayuda. |
| [Seguimiento de lotes · .dint][lotes] | Explora datos de inventario y seguimiento. |
| [Rendimiento de procesos · .dint][procesos] | Consulta y compara medidas de duración. |
| [Manual de puesta en marcha · .dint][manual] | Recorre una lista de comprobación y el diagnóstico por pestañas. |
| [Dossier de proyectos Ribera · .dint][ribera] | Filtra una cartera de proyectos y consulta los indicadores y el gráfico de costes. |
| [Informe visual de energía · .dint][energia] | Explora un gráfico con valores positivos, negativos y ausentes. |

[Catálogo completo · 32 archivos y sus fuentes](Examples/README.es.md)

## SDK y herramientas para desarrolladores

Genera documentos desde tu aplicación con **.NET 10 y C#**, **Node.js y TypeScript** o **Python**. El [SDK](Sdk/README.es.md) incluye los tres paquetes, el esquema y ejemplos. En .NET puedes crear páginas, adjuntar recursos y evaluar las reglas con el mismo motor que utiliza Dinter.

[Instalación y ejemplos en los tres lenguajes](Sdk/README.es.md) · [CLI de .NET](Tool/Program.cs) · [Pruebas con agentes](Tests/AgentChecks/README.md)

**[Descargar SDK para los tres lenguajes][sdk]** · [SHA-256][checksums]

[.NET (ZIP)](https://github.com/xenano-labs/dinter/releases/latest/download/Dinter-NuGet.zip) · [Node.js](https://github.com/xenano-labs/dinter/releases/latest/download/Dinter-Node.tgz) · [Python (ZIP)](https://github.com/xenano-labs/dinter/releases/latest/download/Dinter-Python.zip) · [Fuentes de Python](https://github.com/xenano-labs/dinter/releases/latest/download/Dinter-Python-source.tar.gz)

## Proyecto y licencias

- [Compilar y contribuir](CONTRIBUTING.es.md) · [Informar de una vulnerabilidad](SECURITY.md#comunicar-un-problema-de-seguridad) · [Especificación del formato](Spec/ESPECIFICACION.md)
- [MPL 2.0](LICENSE) para el código y el esquema. [CC BY 4.0](Spec/LICENSE.md) para la documentación del formato. [Política de marca](TRADEMARKS.md).

[release]: https://github.com/xenano-labs/dinter/releases/latest
[windows]: https://github.com/xenano-labs/dinter/releases/latest/download/Dinter-Windows-x64-Setup.exe
[portable]: https://github.com/xenano-labs/dinter/releases/latest/download/Dinter-Windows-x64-portable.zip
[amd64]: https://github.com/xenano-labs/dinter/releases/latest/download/Dinter-Linux-amd64.deb
[arm64]: https://github.com/xenano-labs/dinter/releases/latest/download/Dinter-Linux-arm64.deb
[android]: https://github.com/xenano-labs/dinter/releases/latest/download/Dinter-Android.apk
[checksums]: https://github.com/xenano-labs/dinter/releases/latest/download/Dinter-SHA256.txt
[lotes]: https://github.com/xenano-labs/dinter/releases/latest/download/Seguimiento-Lotes.dint
[procesos]: https://github.com/xenano-labs/dinter/releases/latest/download/Rendimiento-Procesos.dint
[manual]: https://github.com/xenano-labs/dinter/releases/latest/download/Manual-Puesta-en-Marcha.dint
[ribera]: https://github.com/xenano-labs/dinter/releases/latest/download/Dossier-Ribera.dint
[energia]: https://github.com/xenano-labs/dinter/releases/latest/download/Informe-Energia.dint
[ladera]: https://github.com/xenano-labs/dinter/releases/latest/download/Ladera-Solar.es.dint
[marea]: https://github.com/xenano-labs/dinter/releases/latest/download/Marea-Norte.es.dint
[marea-pdf]: https://github.com/xenano-labs/dinter/releases/latest/download/Marea-Norte.es.pdf
[inputs]: https://github.com/xenano-labs/dinter/releases/latest/download/Inputs.es.dint
[cinema]: https://github.com/xenano-labs/dinter/releases/latest/download/Cinema-es.dint
[decision]: https://github.com/xenano-labs/dinter/releases/latest/download/Decision-es.dint
[catalog]: https://github.com/xenano-labs/dinter/releases/latest/download/Catalog-es.dint
[lesson]: https://github.com/xenano-labs/dinter/releases/latest/download/Lesson-es.dint
[plazos]: https://github.com/xenano-labs/dinter/releases/latest/download/Plazos-de-entrega.dint
[sdk]: https://github.com/xenano-labs/dinter/releases/latest/download/Dinter-SDK.zip

[passenger]: https://github.com/xenano-labs/dinter/releases/latest/download/Passenger-es.dint
[solar]: https://github.com/xenano-labs/dinter/releases/latest/download/Solar-es.dint
[kitchen]: https://github.com/xenano-labs/dinter/releases/latest/download/Kitchen-es.dint
[machine]: https://github.com/xenano-labs/dinter/releases/latest/download/Machine-es.dint
[habitat]: https://github.com/xenano-labs/dinter/releases/latest/download/Habitat-es.dint
[insurance]: https://github.com/xenano-labs/dinter/releases/latest/download/Insurance-es.dint

[encendidas]: https://github.com/xenano-labs/dinter/releases/latest/download/Encendidas-es.dint
[plaza]: https://github.com/xenano-labs/dinter/releases/latest/download/Plaza-es.dint
