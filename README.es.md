# Dinter

<img src="Viewer/Assets/Dinter.svg" width="72" height="72" alt="Logo de Dinter">

**Documentos interactivos creados con LLMs y programas, listos para abrir sin conexión. · Beta pública** &nbsp; [Read in English](README.md)

**Dinter** es el lector de documentos interactivos **.dint**. El visor actualizado también abre los archivos .dinter existentes. Para abrir .dint, usa una versión del lector que admita esta extensión.

Dinter está pensado para que un asistente de IA o un programa **genere el documento directamente a partir de datos**. Por eso el proceso de creación usa un manifiesto JSON con un esquema público y un empaquetador, sin un editor dedicado. El resultado es un solo archivo .dint con vistas, filtros, cálculos, imágenes y secciones plegables. El destinatario lo abre en un visor nativo. Puede explorarlo sin conexión y sin necesitar un LLM.

[Descargar el visor](https://github.com/xenano-labs/dinter/releases) · [Descargar el ejemplo](Examples/ladera/Ladera-Solar.dint?raw=1) · [Especificación del formato](Spec/ESPECIFICACION.md)

Usa el selector de la cabecera del visor para elegir español, inglés o el idioma del sistema. El texto del documento conserva el idioma de su autor.

## Usar Dinter con un LLM

1. **Dale el formato.** Comparte el [esquema JSON v1](Spec/manifest.schema.json), un [manifiesto de ejemplo](Examples/ladera/manifest.json) y tus datos.
2. **Pídele que cree el documento.** Si puede usar la CLI, debe empaquetar y validar el .dint antes de adjuntarlo. Si solo devuelve texto, pídele el manifiesto JSON y los recursos que haga falta preparar.
3. **Para que lea un documento, dale el archivo o su JSON.** Si el asistente puede abrir archivos y ejecutar la CLI, puede inspeccionar un Dinter interactivo v1. Si la plataforma rechaza el adjunto, puedes darle el JSON exportado.

**¿Hay que registrar la extensión?** No. Puedes crear, compartir y abrir .dint sin registro. La asociación con el visor se hace en cada sistema. Registrar un tipo MIME ante IANA es un paso distinto y no hace que un asistente aprenda a leer el formato.

**[Guía de creación y lectura con LLMs](docs/llm.es.md)** · [Índice de integración](llms.txt)

### Da a tus documentos un diseño propio

En Codex, abre este repositorio como proyecto y pide **`Usa $dinter-documents`**. La skill ayuda al agente a diseñar la experiencia de lectura y combinar formularios, filtros, métricas, comparativas y multimedia. Por ejemplo, puede reunir en una tarjeta un campo con icono, ayuda y un botón para borrar, junto al total que se recalcula al escribir. [Ver el manifiesto](Examples/inputs/manifest.es.json) · [Descargar el ejemplo para un visor compatible con `input`](Examples/inputs/Inputs.es.dint?raw=1)

Si quieres repetir tu diseño en futuros informes, crea **`.agents/skills/mi-diseno-dinter/SKILL.md`** en la carpeta raíz del proyecto que abras en Codex. Escribe ahí tu paleta, los iconos que usas y las reglas de presentación. Abre un chat nuevo en ese proyecto y pide **`Usa $dinter-documents y $mi-diseno-dinter`**. Si tu asistente solo acepta adjuntos, comparte el `SKILL.md`, el esquema y un manifiesto de ejemplo. [Plantilla para copiar y pasos completos](docs/llm.es.md#crear-tu-propia-skill-de-diseño)

[Ver el campo con icono, ayuda y borrado en Android](docs/screenshots/android-inputs-es.png) · [Ver el mismo informe en Windows](docs/screenshots/inputs-es.png)

**Imágenes y vídeo.** Pide al asistente que empaquete imágenes PNG o JPEG y añada un bloque de vídeo con una URL HTTPS directa a un MP4. Las imágenes viajan dentro del documento y se ven sin conexión. Windows y Android reproducen el vídeo dentro del documento con conexión. Los visores de Linux, macOS y iOS lo abren mediante un enlace externo. [Ejemplos de imágenes y vídeo para el asistente](docs/llm.es.md#añadir-imágenes-y-vídeo)

![Dinter en Windows con la portada y la cabecera de Ladera Solar y una ilustración fotovoltaica](docs/screenshots/desktop-cover.png)

## Pruébalo en dos minutos

1. Instala el visor de tu dispositivo con la tabla de abajo y descarga [Ladera Solar.dint](Examples/ladera/Ladera-Solar.dint?raw=1), un informe ficticio con seis sectores de una planta.
2. Ábrelo en Dinter, entra en **Producción** y elige **En revisión** en **Estado**. El informe pasa de **776 MWh en 6 sectores** a **223 MWh en 2 sectores**.
3. Ordena por producción, marca las dos filas y pulsa **Comparar**. En **Criterios** puedes desplegar cómo se calcula el total. Puedes hacer toda la prueba sin conexión.

En **Portada**, pulsa **Escuchar audio** para oír una breve descripción de la ilustración sin conexión. La transcripción está debajo del control. Con conexión, abre **Vídeo** para reproducir el clip de demostración de MDN. [Archivo MP4](https://developer.mozilla.org/shared-assets/videos/flower.mp4)

![Informe filtrado con 223 MWh, dos sectores visibles y controles de comparación](docs/screenshots/desktop-filter.png)

<details>
<summary>Ver el mismo informe en Android y Linux</summary>

| Android | Linux |
|---|---|
| <img src="docs/screenshots/android-reader-es.png" width="240" alt="Android con dos sectores filtrados y un total de 223 MWh"> | <img src="docs/screenshots/linux-filter.png" width="620" alt="Ubuntu con el mismo filtro y los indicadores recalculados"> |

</details>

## Instalar y abrir un documento

Descarga el archivo correspondiente desde [GitHub Releases](https://github.com/xenano-labs/dinter/releases). Los visores son gratuitos para particulares y organizaciones, con cualquier tamaño o volumen de uso.

| Plataforma | Instalación y primer uso | Comprobación |
|---|---|---|
| Windows x64 | Ejecuta **Dinter-Windows-x64-Setup.exe**. Abre un .dint con doble clic o usa **Abrir documento**. | Los dos modos se comprobaron con pruebas automatizadas del visor de Windows. |
| Android | Abre el APK en un dispositivo de 64 bits con Android 8 o posterior. Si Android lo pide, permite instalar desde la aplicación que abrió el APK. En Dinter, elige **Abrir documento**. | Probado en Android 16 en modo avión. Un usuario también confirmó que el APK funcionó en su dispositivo. |
| Linux | En Debian o Ubuntu, instala el .deb de amd64 o arm64 desde el instalador de paquetes. En la terminal puedes usar **sudo apt install ./Dinter-Linux-amd64.deb**, cambiando el nombre si usas ARM64. | En Ubuntu se ejecutó el visor extraído del paquete x64. La prueba completa del instalador está pendiente en ambas arquitecturas. |
| macOS | Descarga el ZIP para Apple Silicon o Intel, descomprímelo y mueve **Dinter.app** a **Aplicaciones**. | Paquetes preliminares compilados de forma cruzada. Quedan pendientes la prueba en macOS y la notarización de Apple. |
| iOS y iPadOS | El [proyecto iOS](iOS/README.md) está disponible para compilar en un Mac. | El código administrado compila. Quedan pendientes el instalador firmado y la prueba en dispositivo. |

El ejemplo está disponible en [español](Examples/ladera/Ladera-Solar.dint?raw=1) y [en inglés](Examples/ladera-en/Ladera-Solar.en.dint?raw=1). Si tu sistema aún no ha asociado la extensión, inicia Dinter y usa **Abrir documento**. Los enlaces y el contenido multimedia remoto dependen de la conexión del dispositivo.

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
| Español | [Descargar PDF](Examples/marea/es/Marea-Norte.es.pdf?raw=1) · 62.956 bytes | [Descargar Dinter](Examples/marea/es/Marea-Norte.es.dint?raw=1) · 11.719 bytes |
| Inglés | [Descargar PDF](Examples/marea/en/Marea-Norte.en.pdf?raw=1) · 62.376 bytes | [Descargar Dinter](Examples/marea/en/Marea-Norte.en.dint?raw=1) · 11.599 bytes |

Las dos versiones usan el mismo [generador de datos sintéticos](Examples/marea/generate.py). Los tamaños se midieron en estos archivos. El consumo de memoria del visor queda por medir.

![Las tres vistas de Dinter y dos coberturas filtradas por familia y estado](docs/screenshots/marea-filter-es.png)

## Importar desde HTML

En Windows, **Abrir HTML** importa el HTML compatible a controles nativos y permite guardarlo como .dint. El JavaScript propio y los comportamientos HTML sin equivalencia deben expresarse mediante controles de Dinter.

## Proyecto y licencias

- [Compilar y contribuir](CONTRIBUTING.es.md) · [Informar de una vulnerabilidad](SECURITY.md)
- [MPL 2.0](LICENSE) para el código del proyecto y el esquema de datos.
- [CC BY 4.0](Spec/LICENSE.md) para la documentación del formato.
- [Política de marca](TRADEMARKS.md) para el nombre, logotipo y releases oficiales de Dinter.
