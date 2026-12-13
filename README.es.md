# Dinter

<img src="Viewer/Assets/Dinter.svg" width="72" height="72" alt="Logo de Dinter">

[Read in English](README.md)

Dinter es un editor nativo para crear informes, manuales y catálogos interactivos. Comparte el resultado en un solo archivo `.dint`. Quien lo abre puede navegar, filtrar, comparar y consultar el contenido incluido sin conexión.

## Descargar Dinter 2.2.0 Preview

| Plataforma | Instalador |
|---|---|
| Windows x64 | [Instalador EXE][windows] · [Versión portátil ZIP][portable] |
| Linux | [DEB amd64][amd64] · [DEB arm64][arm64] |
| Android de 64 bits, Android 8 o posterior | [APK de Dinter Preview][android]. Actualiza la Preview desde la 2.1.7 y se instala por separado de la beta. |

[Notas de Dinter 2.2.0 Preview][release] · [Sumas SHA-256][checksums] · [Guía de compilación](docs/release.md). macOS, iOS y iPadOS están en desarrollo.

## Crea y edita tu primer documento

1. Abre Dinter y pulsa **Editor** desde el lector. Si ya tienes un documento abierto, podrás editarlo. Desde una pestaña vacía puedes empezar un borrador sin configurar IA.
2. Organiza páginas y bloques. Da formato al texto, enlaza secciones y aplica un tema. Añade imágenes, audio o datos. Puedes crear tablas que el lector filtre y ordene, indicadores que se recalculan y gráficos de barras.
3. Si quieres ayuda, abre **Asistente de autoría** en escritorio o **IA** en Android. Puedes continuar editando mientras llega la respuesta. Revisa las propuestas antes de aplicarlas. Dinter recuerda el proveedor y el modelo y guarda la clave en el almacén seguro del sistema.
4. Abre **Vista previa**, prueba las interacciones y pulsa **Guardar .dint**. Puedes deshacer y rehacer cambios o recuperar el último borrador local.

[Guía de edición visual](docs/edicion.es.md) · [Guía de autoría con IA](docs/llm.es.md)

## Descargar ejemplos

| Documento | Qué puedes probar | Dinter mínimo |
|---|---|---|
| [Ladera Solar · .dint][ladera] | Filtra sectores, compara filas y escucha el audio incluido. | 2.1.7 |
| [Marea Norte · .dint][marea] · [PDF equivalente][marea-pdf] | Explora 27 coberturas de obra y compáralas. | 2.1.7 |
| [Campos interactivos · .dint][inputs] | Prueba campos tipados y filtros con iconos y ayuda. | 2.1.7 |
| [Seguimiento de lotes · .dint][lotes] | Explora datos de inventario y seguimiento. | 2.1.7 |
| [Rendimiento de procesos · .dint][procesos] | Consulta y compara medidas de duración. | 2.1.7 |
| [Manual de puesta en marcha · .dint][manual] | Recorre una lista de comprobación y el diagnóstico por pestañas. | 2.2.0 |
| [Dossier de proyectos Ribera · .dint][ribera] | Filtra una cartera de proyectos y consulta los indicadores y el gráfico de costes. | 2.2.0 |
| [Informe visual de energía · .dint][energia] | Explora un gráfico con valores positivos, negativos y ausentes. | 2.2.0 |

[Catálogo completo y archivos fuente](Examples/README.es.md)

### Prueba Ladera Solar en dos minutos

Descarga [Ladera Solar][ladera] y ábrelo en Dinter. En **Producción**, elige **En revisión** en **Estado**. El total pasa de **776 MWh en 6 sectores** a **223 MWh en 2 sectores**. Ordena por producción, marca las dos filas y pulsa **Comparar**. En **Criterios** puedes ver cómo se calcula el total.

![Informe Ladera Solar filtrado con 223 MWh y dos sectores visibles](docs/screenshots/desktop-filter.png)

### Compara el mismo dossier en PDF y Dinter

**Marea Norte** presenta los mismos 27 registros en el [PDF de 30 páginas][marea-pdf] y en [tres vistas interactivas de Dinter][marea]. En **Coberturas**, filtra por familia o estado, ordena por límite y compara dos registros.

[Ver la comparativa en Dinter](docs/screenshots/marea-filter-es.png) · [Ver Ladera Solar en Android](docs/screenshots/android-reader-es.png)

## Proyecto y licencias

- [Compilar y contribuir](CONTRIBUTING.es.md) · [Informar de una vulnerabilidad](SECURITY.md#comunicar-un-problema-de-seguridad) · [Especificación del formato](Spec/ESPECIFICACION.md)
- [MPL 2.0](LICENSE) para el código y el esquema. [CC BY 4.0](Spec/LICENSE.md) para la documentación del formato. [Política de marca](TRADEMARKS.md).

[release]: https://github.com/xenano-labs/dinter/releases/tag/dinter-2.2.0-preview
[windows]: https://github.com/xenano-labs/dinter/releases/download/dinter-2.2.0-preview/Dinter-Windows-x64-Setup-2.2.0.exe
[portable]: https://github.com/xenano-labs/dinter/releases/download/dinter-2.2.0-preview/Dinter-Windows-x64-portable.zip
[amd64]: https://github.com/xenano-labs/dinter/releases/download/dinter-2.2.0-preview/Dinter-Linux-amd64.deb
[arm64]: https://github.com/xenano-labs/dinter/releases/download/dinter-2.2.0-preview/Dinter-Linux-arm64.deb
[android]: https://github.com/xenano-labs/dinter/releases/download/dinter-2.2.0-preview/Dinter-Android-preview.apk
[checksums]: https://github.com/xenano-labs/dinter/releases/download/dinter-2.2.0-preview/SHA256SUMS.txt
[lotes]: https://github.com/xenano-labs/dinter/releases/download/dinter-2.2.0-preview/Seguimiento-Lotes.dint
[procesos]: https://github.com/xenano-labs/dinter/releases/download/dinter-2.2.0-preview/Rendimiento-Procesos.dint
[manual]: https://github.com/xenano-labs/dinter/releases/download/dinter-2.2.0-preview/Manual-Puesta-en-Marcha.dint
[ribera]: https://github.com/xenano-labs/dinter/releases/download/dinter-2.2.0-preview/Dossier-Ribera.dint
[energia]: https://github.com/xenano-labs/dinter/releases/download/dinter-2.2.0-preview/Informe-Energia.dint
[ladera]: https://github.com/xenano-labs/dinter/releases/download/dinter-2.1.5-preview/Ladera-Solar.es.dint
[marea]: https://github.com/xenano-labs/dinter/releases/download/dinter-2.1.5-preview/Marea-Norte.es.dint
[marea-pdf]: https://github.com/xenano-labs/dinter/releases/download/dinter-2.1.5-preview/Marea-Norte.es.pdf
[inputs]: https://github.com/xenano-labs/dinter/releases/download/dinter-2.2.0-preview/Inputs.es.dint
