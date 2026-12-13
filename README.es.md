# Dinter

<img src="Viewer/Assets/Dinter.svg" width="72" height="72" alt="Logo de Dinter">

[Read in English](README.md)

Dinter es un editor nativo de documentos interactivos. Crea informes, manuales y catálogos que el lector puede recorrer, filtrar y consultar. Comparte el resultado en un solo archivo `.dint`. El contenido incluido se puede consultar sin conexión.

## Qué puedes hacer con el editor

- **Diseñar visualmente.** Organiza páginas y bloques, da formato al texto, enlaza secciones y aplica un tema. Combina texto, imágenes y audio en el mismo documento.
- **Presentar datos interactivos.** Edita conjuntos de datos y crea tablas que el lector puede ordenar y filtrar, indicadores que se recalculan y gráficos de barras.
- **Revisar antes de compartir.** Comprueba las interacciones en la vista previa, deshaz o rehaz cambios y recupera el último borrador local.
- **Combinar la edición manual y la IA.** Abre **Editor** desde el lector para empezar o editar un archivo. En el mismo borrador puedes pedir ideas, una primera versión o cambios concretos. Revisa las propuestas antes de aplicarlas.

En Windows y Linux, el asistente se abre junto al editor cuando hay espacio. En Android, alterna entre **Editor** e **IA** sin salir del borrador. Puedes editar sin configurar un proveedor. Si conectas uno, Dinter recuerda el modelo y usa el almacén seguro del sistema para la clave.

La edición visual, los temas y los gráficos de barras descritos aquí corresponden a **Dinter 2.2.0**, actualmente en versión candidata. [Guía de edición visual](docs/edicion.es.md) · [Guía de autoría con IA](docs/llm.es.md)

## Instalar Dinter

Estos instaladores corresponden a la versión publicada **2.1.7 Preview**.

| Plataforma | Descarga |
|---|---|
| Windows x64 | [Instalador EXE](https://github.com/xenano-labs/dinter/releases/download/dinter-2.1.7-preview/Dinter-Windows-x64-Setup-2.1.7.exe) |
| Linux | [DEB amd64](https://github.com/xenano-labs/dinter/releases/download/dinter-2.1.7-preview/Dinter-Linux-amd64.deb) · [DEB arm64](https://github.com/xenano-labs/dinter/releases/download/dinter-2.1.7-preview/Dinter-Linux-arm64.deb) |
| Android de 64 bits, Android 8 o posterior | [APK de Dinter Preview](https://github.com/xenano-labs/dinter/releases/download/dinter-2.1.7-preview/Dinter-Android-preview.apk) · Se instala por separado de la beta. |

macOS, iOS y iPadOS están en desarrollo. [Notas de la versión y sumas de verificación](https://github.com/xenano-labs/dinter/releases/tag/dinter-2.1.7-preview) · [Guía de compilación](docs/release.md)

## Prueba un documento

Descarga [Ladera Solar](https://github.com/xenano-labs/dinter/releases/download/dinter-2.1.5-preview/Ladera-Solar.es.dint) y ábrelo con Dinter 2.1.7. En **Producción**, filtra por **En revisión** para ver cómo cambia el total de 776 a 223 MWh. Selecciona las dos filas para compararlas.

Con un lector 2.2.0 puedes probar también los temas y el gráfico del [Dossier de proyectos Ribera](Examples/presentacion/Dossier-Ribera.dint). [Catálogo de ejemplos](Examples/README.es.md)

## Proyecto y licencias

- [Compilar y contribuir](CONTRIBUTING.es.md) · [Informar de una vulnerabilidad](SECURITY.md#comunicar-un-problema-de-seguridad) · [Especificación del formato](Spec/ESPECIFICACION.md)
- [MPL 2.0](LICENSE) para el código y el esquema. [CC BY 4.0](Spec/LICENSE.md) para la documentación del formato. [Política de marca](TRADEMARKS.md).
