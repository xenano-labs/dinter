# Dinter

<img src="Viewer/Assets/Dinter.svg" width="72" height="72" alt="Logo de Dinter">

**Documentos interactivos creados con LLM y programas, listos para abrir sin conexión. · Beta pública** &nbsp; [README en inglés](README.md)

## Crea un .dint con tu asistente

Adjunta los archivos de origen —imágenes, datos, PDF, Word, Excel, PowerPoint o un script como referencia— y describe el resultado que quieres. Pide al asistente que **te devuelva el archivo `.dint` completo y validado**, listo para abrir en Dinter.

> Crea un documento interactivo Dinter con mis archivos. Usa la hoja de cálculo para crear una tabla con filtros y un total que se recalcule. Usa la imagen adjunta en la portada. Devuélveme el archivo `Informe.dint` listo para abrir.

Elige un asistente que pueda leer tus adjuntos, generar archivos binarios y devolvértelos. Si necesita conocer el formato, comparte la [especificación pública](Spec/ESPECIFICACION.md). El asistente crea el `manifest.json`, que describe el contenido y las interacciones, y lo empaqueta junto con los recursos dentro del `.dint`. Tú solo preparas la petición y los archivos de origen.

[Skill dinter-documents](.agents/skills/dinter-documents/SKILL.md) · [Guía de creación y lectura](docs/llm.es.md)

La skill guía al asistente durante toda la creación, desde el contenido y el estilo hasta el empaquetado y la validación. Si tu asistente admite skills, actívala. Si lee instrucciones adjuntas, puedes pasarle el archivo `SKILL.md`. El formato se puede implementar con cualquier herramienta compatible. La CLI de Dinter es un empaquetador opcional.

[Instalar Dinter](#instalar-y-abrir-un-documento) · [Descargar el ejemplo](Examples/ladera/Ladera-Solar.dint?raw=1)

Usa el selector de la cabecera del visor para elegir español, inglés o el idioma del sistema. El texto del documento conserva el idioma de su autor.

### Da a tus documentos un diseño propio

Incluye tu paleta, iconos y criterios de presentación en la petición o adjunta una guía de marca. Para reutilizar las mismas instrucciones, usa la [plantilla de diseño](docs/llm.es.md#crear-tu-propia-skill-de-diseño).

[Ver el campo con icono, ayuda y borrado en Android](docs/screenshots/android-inputs-es.png) · [Ver el mismo informe en Windows](docs/screenshots/inputs-es.png)

### Añade vídeo a un documento

**Añade YouTube sin alojar archivos.** En YouTube, pulsa **Compartir → Copiar enlace**. Dale la URL al asistente y pídele que añada un bloque `link` con título en tu `.dint`. Abre el enlace en Dinter y pulsa **Reproducir** en el reproductor oficial de YouTube. Requiere internet. Si la reproducción integrada no está disponible, pulsa **Abrir en YouTube**.

**Reproduce un MP4.** Usa un bloque `video` con la URL HTTPS directa al archivo MP4. En Windows y Android, pulsa **Reproducir** para verlo en Dinter. [Ejemplos de imágenes y vídeo para el asistente](docs/llm.es.md#añadir-imágenes-y-vídeo)

**Ofrece un MP4 para ver sin conexión.** Si tienes permiso para distribuirlo, dale al asistente su URL HTTPS directa y su tamaño exacto en bytes. Pídele un bloque `video` con ese tamaño en `offlineBytes` (máximo 128 MiB). Dinter muestra el tamaño en **Guardar para ver sin conexión** antes de descargar. Una vez guardado, pulsa **Reproducir MP4 guardado**. Los enlaces de YouTube se reproducen siempre con conexión. Si la información debe viajar dentro del documento, incluye una transcripción o un audio empaquetado.

![Dinter en Windows con la portada y la cabecera de Ladera Solar y una ilustración fotovoltaica](docs/screenshots/desktop-cover.png)

## Pruébalo en dos minutos

1. Si instalas el visor con los enlaces de abajo, descarga el ejemplo en español de [esa misma publicación](https://github.com/xenano-labs/dinter/releases/tag/beta-0.1.4). Si compilaste el visor desde esta revisión, descarga [Ladera Solar.dint](Examples/ladera/Ladera-Solar.dint?raw=1). Ambos muestran seis sectores de una planta ficticia.
2. Ábrelo en Dinter, entra en **Producción** y elige **En revisión** en **Estado**. El informe pasa de **776 MWh en 6 sectores** a **223 MWh en 2 sectores**.
3. Ordena por producción, marca las dos filas y pulsa **Comparar**. En **Criterios** puedes desplegar cómo se calcula el total. Puedes hacer toda la prueba sin conexión.

En **Portada**, pulsa **Escuchar audio** para oír una breve descripción de la ilustración sin conexión. La transcripción está debajo del control. En **Vídeo**, usa **Guardar para ver sin conexión** para guardar el clip de MDN, o pulsa **Reproducir el vídeo de ejemplo de YouTube** para probar el reproductor en línea. [Archivo MP4](https://developer.mozilla.org/shared-assets/videos/flower.mp4)

![Informe filtrado con 223 MWh, dos sectores visibles y controles de comparación](docs/screenshots/desktop-filter.png)

<details>
<summary>Ver el informe en Android</summary>

<img src="docs/screenshots/android-reader-es.png" width="240" alt="Android con dos sectores filtrados y un total de 223 MWh">

</details>

## Instalar y abrir un documento

Los visores son gratuitos para particulares y organizaciones, con cualquier tamaño o volumen de uso.

| Plataforma | Instalación y primer uso |
|---|---|
| [Instalador de Windows x64 (.exe)](https://github.com/xenano-labs/dinter/releases/download/beta-0.1.4/Dinter-Windows-x64-Setup.exe) | Ejecuta el instalador y elige **Abrir documento** en Dinter. Windows puede mostrar un aviso de SmartScreen porque el instalador beta es un ejecutable sin firma. |
| [Instalador de Android (.apk)](https://github.com/xenano-labs/dinter/releases/download/beta-0.1.4/Dinter-Android-0.1.4-beta.apk) | Abre el APK en un dispositivo de 64 bits con Android 8 o posterior. Se instala como **Dinter Beta** junto a Dinter. En Dinter Beta, elige **Abrir documento** y selecciona el archivo .dint tal como lo descargaste. |
| Linux | [Descargar amd64 (.deb)](https://github.com/xenano-labs/dinter/releases/download/beta-0.1.4/Dinter-Linux-amd64.deb) o [descargar arm64 (.deb)](https://github.com/xenano-labs/dinter/releases/download/beta-0.1.4/Dinter-Linux-arm64.deb). |
| macOS | [Descargar para Apple Silicon (.zip)](https://github.com/xenano-labs/dinter/releases/download/beta-0.1.4/Dinter-macOS-Apple-Silicon.zip) o [descargar para Intel (.zip)](https://github.com/xenano-labs/dinter/releases/download/beta-0.1.4/Dinter-macOS-Intel.zip). Las aplicaciones de macOS aún carecen de notarización de Apple. |

Si tu sistema aún no ha asociado la extensión, inicia Dinter y usa **Abrir documento**. Los enlaces y el contenido multimedia remoto dependen de la conexión del dispositivo.

## Lee el informe a tu ritmo

| Uso | Qué puede hacer el lector |
|---|---|
| Informe mensual | Filtrar y ordenar una tabla y ver cómo cambian los indicadores según las filas visibles. |
| Catálogo o comparativa | Buscar entradas, consultar el detalle individual y comparar las filas seleccionadas. |
| Manual o guía | Explorar capítulos, pestañas, secciones plegables, imágenes y enlaces. |
| Publicación con páginas fieles al original | Navegar por el índice y saltar a un texto resaltado mientras conserva la maquetación de la página. |

Los documentos interactivos combinan un modelo de datos y controles nativos. El modo de página fija conserva el aspecto de una publicación original y añade índice y búsqueda. Las funciones de cada archivo dependen de cómo se creó y de la versión del visor.

### De 30 páginas impresas a tres vistas

Un informe impreso de 30 páginas puede organizarse en tres vistas: **Resumen**, **Explorar los datos** y **Metodología**. El lector filtra una tabla común y despliega los detalles cuando los necesita. La reducción se refiere a lo que tiene que leer de corrido. El resultado depende del contenido y del diseño del informe.

**Número de páginas, espacio en disco y memoria son medidas distintas.** Ladera Solar reúne tres vistas de informe, una demostración de vídeo, seis filas de datos y una ilustración empaquetada. El MP4 se obtiene por separado al reproducirlo. Un PDF de texto puede pesar menos que un Dinter con imágenes grandes. Para comparar, hay que usar la misma información y calidad de imagen y medir por separado el espacio en disco y la memoria del visor.

### Compara el mismo dossier sintético

**Marea Norte** es un dossier de coberturas de obra ficticio, organizado como un informe tradicional con portada, resumen, 27 fichas y criterios. En Dinter, los mismos 27 registros se consultan desde **tres vistas**. En **Coberturas**, filtra por familia o estado, ordena por límite y compara dos registros.

| Idioma | PDF · 30 páginas | Dinter · 3 vistas interactivas |
|---|---|---|
| Español | [Descargar PDF](Examples/marea/es/Marea-Norte.es.pdf?raw=1) · 62.956 bytes | [Descargar Dinter](Examples/marea/es/Marea-Norte.es.dint?raw=1) · 12.122 bytes |

Las dos versiones usan el mismo [generador de datos sintéticos](Examples/marea/generate.py). Los tamaños se midieron en estos archivos. El consumo de memoria del visor queda por medir.

![Las tres vistas de Dinter y dos coberturas filtradas por familia y estado](docs/screenshots/marea-filter-es.png)

## Importar desde HTML

En Windows, **Abrir HTML** importa el HTML compatible a controles nativos y permite guardarlo como .dint. El JavaScript propio y los comportamientos HTML sin equivalencia deben expresarse mediante controles de Dinter.

## Proyecto y licencias

- [Compilar y contribuir](CONTRIBUTING.es.md) · [Informar de una vulnerabilidad](SECURITY.md#comunicar-un-problema-de-seguridad)
- [MPL 2.0](LICENSE) para el código del proyecto y el esquema de datos.
- [CC BY 4.0](Spec/LICENSE.md) para la documentación del formato.
- La política de marca cubre el nombre, el logotipo y las versiones oficiales de Dinter. [Política de marca en inglés](TRADEMARKS.md)
