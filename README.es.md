<p align="center"><img src="Viewer/Assets/Dinter.png" width="72" alt="Dinter"></p>

# Dinter

**Documentos abiertos e interactivos que puedes usar sin conexión.** &nbsp; [Read in English](README.md)

Dinter es un formato de archivo y un visor nativo para informes, catálogos y guías que necesitan explorarse. Un solo archivo .dinter puede reunir una portada ilustrada, datos consultables, filtros, comparaciones y secciones plegables. Comparte el archivo y la otra persona podrá explorarlo en su dispositivo. La lectura del contenido local funciona sin cuenta, suscripción ni servicio en la nube.

[Descargar el visor](https://github.com/xenano-labs/dinter/releases) · [Descargar el ejemplo](Examples/ladera/Ladera-Solar.dinter?raw=1) · [Especificación del formato](Spec/ESPECIFICACION.md)

![Dinter en Windows con la portada y la cabecera de Ladera Solar y una ilustración fotovoltaica](docs/screenshots/desktop-cover.png)

## Pruébalo en dos minutos

1. Instala el visor de tu dispositivo con la tabla de abajo y descarga [Ladera Solar.dinter](Examples/ladera/Ladera-Solar.dinter?raw=1), un informe ficticio con seis sectores de una planta.
2. Ábrelo en Dinter, entra en **Producción** y elige **En revisión** en **Estado**. El informe pasa de **776 MWh en 6 sectores** a **223 MWh en 2 sectores**.
3. Ordena por producción, marca las dos filas y pulsa **Comparar**. En **Criterios** puedes desplegar cómo se calcula el total. Puedes hacer toda la prueba sin conexión.

![Informe filtrado con 223 MWh, dos sectores visibles y controles de comparación](docs/screenshots/desktop-filter.png)

<details>
<summary>Ver el mismo informe en Android y Linux</summary>

| Android | Linux |
|---|---|
| <img src="docs/screenshots/android-filter.png" width="240" alt="Android con dos sectores filtrados y un total de 223 MWh"> | <img src="docs/screenshots/linux-filter.png" width="620" alt="Ubuntu con el mismo filtro y los indicadores recalculados"> |

</details>

## Instalar y abrir un documento

Descarga el archivo correspondiente desde [GitHub Releases](https://github.com/xenano-labs/dinter/releases). Los visores son gratuitos para particulares y organizaciones, con cualquier tamaño o volumen de uso.

| Plataforma | Instalación y primer uso | Comprobación |
|---|---|---|
| Windows x64 | Ejecuta **Instalar-Dinter-2.0.exe**. Abre un .dinter con doble clic o usa **Abrir documento**. | Los dos modos se comprobaron con pruebas automatizadas del visor de Windows. |
| Android | Abre el APK en un dispositivo de 64 bits con Android 8 o posterior. Si Android lo pide, permite instalar desde la aplicación que abrió el APK. En Dinter, elige **Abrir documento**. | Probado en Android 16 en modo avión. Un usuario también confirmó que el APK funcionó en su dispositivo. |
| Linux | En Debian o Ubuntu, instala el .deb de amd64 o arm64 desde el instalador de paquetes. En la terminal puedes usar **sudo apt install ./Dinter-Linux-amd64.deb**, cambiando el nombre si usas ARM64. | Se abrió el paquete x64 y se probó el filtrado en Ubuntu. Se comprobó la estructura del paquete ARM64. |
| macOS | Descarga el ZIP para Apple Silicon o Intel, descomprímelo y mueve **Dinter.app** a **Aplicaciones**. | Paquetes preliminares compilados de forma cruzada. Quedan pendientes la prueba en macOS y la notarización de Apple. |
| iOS y iPadOS | El [proyecto iOS](iOS/README.md) está disponible para compilar en un Mac. | El código administrado compila. Quedan pendientes el instalador firmado y la prueba en dispositivo. |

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

**Número de páginas, espacio en disco y memoria son medidas distintas.** Ladera Solar reúne tres vistas, seis filas de datos y una ilustración en **10.799 bytes**. Esa cifra mide solo este archivo. Un PDF de texto puede pesar menos que un Dinter con imágenes grandes. Para comparar, hay que usar la misma información y calidad de imagen y medir por separado el espacio en disco y la memoria del visor.

## Crea un documento con IA o con un programa

El flujo de creación usa un **manifiesto y recursos locales**. El esquema define qué muestran los controles y cómo se conectan con los datos. Puedes generar esos materiales con un asistente de IA, un script o un sistema de reporting, sin necesidad de un editor dedicado. El visor abre el documento publicado en solo lectura y los cambios de filtro afectan a la sesión de lectura.

Adjunta el [esquema](Spec/manifest.schema.json) y el [manifiesto de ejemplo](Examples/ladera/manifest.json) a tu asistente y prueba esta instrucción:

> Crea un manifiesto Dinter v1 para un informe mensual de operaciones. Usa tres vistas para el resumen, la exploración de datos y la metodología. Incluye un desplegable de estado que filtre una tabla y un indicador que sume los valores numéricos de las filas visibles. Pon la ilustración de portada en la carpeta recursos. Devuelve el manifiesto y los recursos, o un .dinter validado si puedes ejecutar la CLI. Usa el esquema adjunto e indica qué comprobaciones has ejecutado.

Con el SDK de .NET instalado, puedes empaquetar y validar el ejemplo desde el código del repositorio:

~~~sh
dotnet run --project Tool -- empaquetar Examples/ladera/manifest.json ./Ladera-Solar.dinter
dotnet run --project Tool -- validar ./Ladera-Solar.dinter
dotnet run --project Tool -- inspeccionar ./Ladera-Solar.dinter --json
~~~

En Windows, **Abrir HTML** importa el HTML compatible a controles nativos y permite guardarlo como .dinter. El JavaScript propio y los comportamientos HTML sin equivalencia deben expresarse mediante controles de Dinter.

## ¿Hace falta registrar .dinter?

Para leer o crear documentos no hace falta una cuenta ni registrar la extensión. Cada sistema asocia .dinter con un visor al instalarlo o seleccionarlo. Esa asociación local es distinta de registrar un tipo de medio para Internet. Los proyectos pueden usar la extensión directamente y el registro público del MIME puede hacerse después si resulta útil para la interoperabilidad. Dinter usa **application/vnd.dinter.document** como identificador de tipo de medio. [Registro de tipos de medio de IANA](https://www.iana.org/form/media-types)

## Proyecto y licencias

- [Compilar y contribuir](CONTRIBUTING.md) · [Informar de una vulnerabilidad](SECURITY.md)
- [MPL 2.0](LICENSE) para el código del proyecto y el esquema de datos.
- [CC BY 4.0](Spec/LICENSE.md) para la documentación del formato.
- [Política de marca](TRADEMARKS.md) para el nombre, logotipo y releases oficiales de Dinter.
