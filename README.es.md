# Dinter

<img src="Viewer/Assets/Dinter.svg" width="72" height="72" alt="Logo de Dinter">

**.dint, el nuevo formato para la nueva era.** &nbsp; [Read in English](README.md)

`.dint` amplía lo que puede hacer un documento. Te permite presentar la información con claridad y agilidad, dando a cada idea la forma que mejor la explique. Quien lo abre tiene una experiencia interactiva más rica e intuitiva que le facilita encontrar, entender y utilizar lo que necesita.

Imagina un relato que cambia de rumbo con cada elección, una lección en la que aprender consiste en explorar o un proyecto profesional que cada equipo puede examinar desde sus propias preguntas. Puedes combinar texto, vídeo, audio y datos para inventar la forma de comunicar que pida cada idea.

Dinter te permite crear con la riqueza de un sitio web, sin programar ni usar un IDE. Comparte el resultado en un solo archivo, como cualquier adjunto, sin desplegar servidores ni pagar alojamiento. El contenido incluido se puede explorar sin conexión.

## Instalación por plataforma

Dinter 2.1.7 Preview permite crear, editar y guardar documentos en Windows, Linux y Android. Elige el paquete correspondiente a tu plataforma.

| Plataforma | Edición y descarga |
|---|---|
| Windows x64 | [Instalador EXE de Dinter 2.1.7](https://github.com/xenano-labs/dinter/releases/download/dinter-2.1.7-preview/Dinter-Windows-x64-Setup-2.1.7.exe) |
| Linux | [DEB amd64](https://github.com/xenano-labs/dinter/releases/download/dinter-2.1.7-preview/Dinter-Linux-amd64.deb) y [DEB arm64](https://github.com/xenano-labs/dinter/releases/download/dinter-2.1.7-preview/Dinter-Linux-arm64.deb) |
| Android de 64 bits, Android 8 o posterior | [APK de Dinter Preview](https://github.com/xenano-labs/dinter/releases/download/dinter-2.1.7-preview/Dinter-Android-preview.apk). Se instala por separado de la beta. |

En Android, la Preview 2.1.7 se instala junto a las Preview anteriores. A partir de la 2.1.7, las actualizaciones de la Preview usan el mismo certificado. Para abrir un documento de otra instalación, selecciónalo desde el almacenamiento compartido o compártelo con Dinter 2.1.7 Preview.

**macOS, iOS y iPadOS están en desarrollo.**

Consulta los paquetes y sus sumas de verificación en la [vista previa 2.1.7](https://github.com/xenano-labs/dinter/releases/tag/dinter-2.1.7-preview) o sigue la [guía de compilación](docs/release.md).

**Dinter 2.2.0 es la versión candidata de esta rama.** Añade temas, enlaces dentro de texto, gráficos de barras y edición visual con historial. Los instaladores de la tabla corresponden a la Preview publicada 2.1.7. Los ejemplos v2 requieren un lector compilado a partir de la candidata. [Catálogo de ejemplos](Examples/README.es.md) · [Edición visual](docs/edicion.es.md)

## Crea tu primer documento interactivo

1. Conecta un proveedor. En Android, pulsa **IA** en el lector y el chat se abrirá en una pestaña al conectar. En Windows y Linux, usa **Proveedor de IA** y abre **Editor con IA**. Si pides cambiar de proveedor durante una respuesta, la configuración se abre cuando termina.
2. Describe qué quieres crear y qué podrá hacer el lector. Por ejemplo, pide un informe de producción con una tabla ordenable, un filtro por estado y un total que se recalcule al filtrar. Usa **Adjuntar archivos** para documentos y datos o **Adjuntar imágenes** para incorporar imágenes. Después pulsa **Enviar**.
3. Prueba las interacciones en **Vista previa**. En Android, abre la vista previa desde **Ver resultado** en el chat y encuentra **Contenido** y **Manifiesto** en el menú **⋮**. Usa **Contenido** para ajustar el borrador o **Manifiesto** para editar la definición completa.
4. Pulsa **Guardar .dint** para validar y empaquetar el documento. Comparte el archivo para que sus destinatarios lo exploren en Dinter sin necesidad de conectar un proveedor de IA.

La [guía de autoría](docs/llm.es.md) explica cómo conectar Ollama, OpenAI, Anthropic o Google Gemini y cómo usar los adjuntos. El editor incorpora la [skill de autoría](.agents/skills/dinter-documents/SKILL.md) y el [esquema .dint](Spec/manifest.schema.json).

## Pruébalo en dos minutos

1. Descarga el informe interactivo [Ladera-Solar.es.dint][ladera-solar-descarga]. Contiene datos de seis sectores de una planta ficticia.
2. Ábrelo en Dinter, entra en **Producción** y elige **En revisión** en **Estado**. El informe pasa de **776 MWh en 6 sectores** a **223 MWh en 2 sectores**.
3. Ordena por producción, marca las dos filas y pulsa **Comparar**. En **Criterios** puedes desplegar cómo se calcula el total. Puedes hacer toda la prueba sin conexión.

![Informe filtrado con 223 MWh, dos sectores visibles y controles de comparación](docs/screenshots/desktop-filter.png)

## Crea con asistentes externos o desde código

Entrega la skill y el esquema a un asistente capaz de manejar tus archivos o usa la CLI para empaquetar un manifiesto propio. Los paquetes se pueden leer en cualquier edición compatible de Dinter. [Guía de creación y lectura](docs/llm.es.md) · [Especificación del formato](Spec/ESPECIFICACION.md)

### Da a tus documentos un diseño propio

Incluye tu paleta, iconos y criterios de presentación en la petición o adjunta una guía de marca. Para reutilizar las mismas instrucciones, usa la [plantilla de diseño](docs/llm.es.md#crear-tu-propia-skill-de-diseño).

[Ver el campo con icono, ayuda y borrado en Android](docs/screenshots/android-inputs-es.png) · [Ver el mismo informe en Windows](docs/screenshots/inputs-es.png)

### Añade vídeo a un documento

**Añade YouTube sin alojar archivos.** En YouTube, pulsa **Compartir → Copiar enlace**. Dale la URL al asistente y pídele que añada un bloque `link` con título en tu `.dint`. Abre el enlace en Dinter y pulsa **Reproducir** en el reproductor oficial de YouTube. Requiere internet. Si la reproducción integrada no está disponible, pulsa **Abrir en YouTube**.

**Reproduce un MP4.** Usa un bloque `video` con la URL HTTPS directa al archivo MP4. En Windows y Android, pulsa **Reproducir** para verlo en Dinter. [Ejemplos de imágenes y vídeo para el asistente](docs/llm.es.md#añadir-imágenes-y-vídeo)

**Ofrece un MP4 para ver sin conexión.** Si tienes permiso para distribuirlo, dale al asistente su URL HTTPS directa y su tamaño exacto en bytes. Pídele un bloque `video` con ese tamaño en `offlineBytes` (máximo 128 MiB). Dinter muestra el tamaño en **Guardar para ver sin conexión** antes de descargar. Una vez guardado, pulsa **Reproducir MP4 guardado**. Los enlaces de YouTube se reproducen siempre con conexión. Si la información debe viajar dentro del documento, incluye una transcripción o un audio empaquetado.

![Dinter en Windows con la portada y la cabecera de Ladera Solar y una ilustración fotovoltaica](docs/screenshots/desktop-cover.png)

## Explora el audio y el vídeo del ejemplo

En **Portada**, pulsa **Escuchar audio** para oír una breve descripción de la ilustración sin conexión. La transcripción está debajo del control. En **Vídeo**, usa **Guardar para ver sin conexión** para guardar el clip de MDN, o pulsa **Reproducir el vídeo de ejemplo de YouTube** para probar el reproductor en línea. [Archivo MP4](https://developer.mozilla.org/shared-assets/videos/flower.mp4)

<details>
<summary>Ver el informe en Android</summary>

<img src="docs/screenshots/android-reader-es.png" width="240" alt="Android con dos sectores filtrados y un total de 223 MWh">

</details>

## Lee el informe a tu ritmo

| Uso | Qué puede hacer el lector |
|---|---|
| Informe mensual | Filtrar y ordenar una tabla y ver cómo cambian los indicadores según las filas visibles. |
| Catálogo o comparativa | Buscar entradas, consultar el detalle individual y comparar las filas seleccionadas. |
| Manual o guía | Explorar capítulos, pestañas, secciones plegables, imágenes y enlaces. |
| Publicación con páginas fieles al original | Navegar por el índice y saltar a un texto resaltado mientras conserva la maquetación de la página. |

Los documentos interactivos combinan un modelo de datos y controles nativos. Las funciones de cada archivo dependen de cómo se creó y de la versión del visor.

### De 30 páginas impresas a tres vistas

Un informe impreso de 30 páginas puede organizarse en tres vistas: **Resumen**, **Explorar los datos** y **Metodología**. El lector filtra una tabla común y despliega los detalles cuando los necesita. La reducción se refiere a lo que tiene que leer de corrido. El resultado depende del contenido y del diseño del informe.

**Número de páginas, espacio en disco y memoria son medidas distintas.** Ladera Solar reúne tres vistas de informe, una demostración de vídeo, seis filas de datos y una ilustración empaquetada. El MP4 se obtiene por separado al reproducirlo. Un PDF de texto puede pesar menos que un Dinter con imágenes grandes. Para comparar, hay que usar la misma información y calidad de imagen y medir por separado el espacio en disco y la memoria del visor.

### Compara el mismo dossier sintético

**Marea Norte** es un dossier de coberturas de obra ficticio, organizado como un informe tradicional con portada, resumen, 27 fichas y criterios. En Dinter, los mismos 27 registros se consultan desde **tres vistas**. En **Coberturas**, filtra por familia o estado, ordena por límite y compara dos registros.

| Idioma | PDF · 30 páginas | Dinter · 3 vistas interactivas |
|---|---|---|
| Español | [Descargar PDF][marea-norte-pdf] · 62.956 bytes | [Descargar Dinter][marea-norte-dint] · 12.122 bytes |

[ladera-solar-descarga]: https://github.com/xenano-labs/dinter/releases/download/dinter-2.1.5-preview/Ladera-Solar.es.dint
[marea-norte-pdf]: https://github.com/xenano-labs/dinter/releases/download/dinter-2.1.5-preview/Marea-Norte.es.pdf
[marea-norte-dint]: https://github.com/xenano-labs/dinter/releases/download/dinter-2.1.5-preview/Marea-Norte.es.dint

Las dos versiones usan el mismo [generador de datos sintéticos](Examples/marea/generate.py). Los tamaños se midieron en estos archivos. El consumo de memoria del visor queda por medir.

![Las tres vistas de Dinter y dos coberturas filtradas por familia y estado](docs/screenshots/marea-filter-es.png)

## Importar desde HTML

Para reutilizar contenido que ya tienes en HTML, usa **Abrir HTML** en Windows y guárdalo como `.dint`. La conversión incorpora el contenido compatible mediante controles de Dinter. Las interacciones que dependen de JavaScript se pueden reconstruir con los controles disponibles. [Descargar el ejemplo HTML](https://github.com/xenano-labs/dinter/releases/download/dinter-2.1.5-preview/guia.html)

## Proyecto y licencias

- [Compilar y contribuir](CONTRIBUTING.es.md) · [Informar de una vulnerabilidad](SECURITY.md#comunicar-un-problema-de-seguridad)
- [MPL 2.0](LICENSE) para el código del proyecto y el esquema de datos.
- [CC BY 4.0](Spec/LICENSE.md) para la documentación del formato.
- La política de marca cubre el nombre, el logotipo y las versiones oficiales de Dinter. [Política de marca en inglés](TRADEMARKS.md)
