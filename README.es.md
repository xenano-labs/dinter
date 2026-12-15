# Dinter

<img src="Viewer/Assets/Dinter.svg" width="72" height="72" alt="Logo de Dinter">

[Read in English](README.md)

Dinter es un editor nativo para crear informes, manuales y catálogos interactivos. Monta el documento en el lienzo, prueba sus interacciones y comparte un único archivo `.dint`. Quien lo abre puede navegar, filtrar tablas, comparar registros y usar el contenido incorporado sin conexión.

## Dinter 3 en desarrollo

Esta rama incorpora cálculos locales, texto y gráficos enlazados, estilos, marcadores de lectura y edición asistida por operaciones. Los archivos v3 requieren compilar esta rama. La descarga pública 2.2.2 corresponde a la generación anterior.

**Empieza por el agente.** Configura un proveedor y describe lo que quieres crear. Con el proveedor conectado, el editor ofrece `/infographic`, `/mindmap` y `/interactive`. Revisa la propuesta antes de aplicarla. El destinatario solo necesita el lector v3. Los agentes externos pueden usar la [guía de creación](.agents/skills/dinter-documents/SKILL.md).

Prueba una condición o un cálculo en el constructor de fórmulas. La revisión de publicación localiza reglas sin usar, fuentes pendientes y problemas de contraste. El [banco de pruebas de creación](Tests/AgentChecks/README.md) incluye 30 encargos de ejemplo. Las preferencias de lectura se quedan en tu dispositivo. Tú eliges si guardar respuestas y notas protegidas.

Abre [Luz de patio](Examples/v3/Cinema-es.dint) para explorar una infografía, un mapa por ramas y un simulador. Cambia la asistencia de 120 a 100 y vuelve al resumen. El saldo pasa de 20 € a −100 €.

Prueba la [comparativa de envíos](Examples/v3/Decision-es.dint), el [catálogo de equipos](Examples/v3/Catalog-es.dint) o la [lección de energía](Examples/ladera/Lesson-es.dint). Consulta la [especificación](Spec/ESPECIFICACION.md) y el [SDK](Sdk/README.es.md).

## Descargar Dinter 2.2.2 Preview

| Plataforma | Descarga |
|---|---|
| Windows x64 | [Instalador EXE][windows] · [Versión portátil ZIP][portable] |
| Linux basado en Debian | [DEB amd64][amd64] · [DEB arm64][arm64] |
| Android de 64 bits, Android 8 o posterior | [APK de Dinter Preview][android]. Actualiza la Preview desde 2.1.7 y se instala por separado de la beta. |

[Notas de la versión][release] · [Sumas SHA-256][checksums] · [Guía de compilación](docs/release.md). macOS, iOS y iPadOS están en desarrollo.

## Crea un documento

1. Pulsa **Editor** desde una pestaña vacía para empezar o abre un `.dint` existente. El editor funciona sin configurar IA.
2. En Windows y Linux, coloca controles desde la caja lateral y selecciónalos en el lienzo para editar sus propiedades. En Android, abre **Caja de herramientas**, elige un control y toca un bloque para editarlo. Las secciones y grupos mantienen su contenido visible en el diseño.
3. Combina texto con tablas que permitan buscar, ordenar y comparar, campos que filtren datos, indicadores y gráficos. Importa CSV o Excel en el equipo. Inserta imágenes, enlaza vídeos de YouTube o incorpora WAV y MP4 para reproducirlos sin conexión. Dinter muestra el tamaño estimado antes de incorporar medios.
4. Si quieres que un agente diseñe o revise el documento, usa el **Asistente de autoría** o **IA** en Android. Puedes adjuntar archivos al chat, seguir editando y revisar las propuestas antes de aplicarlas. Dinter recuerda el proveedor y el modelo y guarda la clave en el almacén seguro del sistema.
5. Abre **Vista previa**, prueba las interacciones y guarda el `.dint`. Puedes deshacer y rehacer cambios o recuperar el último borrador local.

[Guía del editor](docs/edicion.es.md) · [Guía de autoría con IA](docs/llm.es.md)

## SDK y herramientas para desarrolladores

[Descargar SDK 0.1.0 para Node.js y Python](https://github.com/xenano-labs/dinter/releases/download/sdk-v0.1.0/Dinter-SDK-0.1.0.zip) · [SHA-256 del SDK](https://github.com/xenano-labs/dinter/releases/download/sdk-v0.1.0/SHA256SUMS.txt)

El [SDK de Dinter](Sdk/README.es.md) permite leer y crear archivos `.dint` desde Node.js, TypeScript y Python. Incluye bibliotecas, comandos de empaquetado e inspección y el esquema de los manifiestos v1 y v2. La [CLI de .NET](Tool/Program.cs) permite también validar el documento con las mismas reglas que usa el lector.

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

[release]: https://github.com/xenano-labs/dinter/releases/tag/v2.2.2
[windows]: https://github.com/xenano-labs/dinter/releases/download/v2.2.2/Dinter-Windows-x64-Setup-2.2.2.exe
[portable]: https://github.com/xenano-labs/dinter/releases/download/v2.2.2/Dinter-Windows-x64-portable.zip
[amd64]: https://github.com/xenano-labs/dinter/releases/download/v2.2.2/Dinter-Linux-amd64.deb
[arm64]: https://github.com/xenano-labs/dinter/releases/download/v2.2.2/Dinter-Linux-arm64.deb
[android]: https://github.com/xenano-labs/dinter/releases/download/v2.2.2/Dinter-Android-preview.apk
[checksums]: https://github.com/xenano-labs/dinter/releases/download/v2.2.2/SHA256SUMS.txt
[lotes]: https://github.com/xenano-labs/dinter/releases/download/v2.2.2/Seguimiento-Lotes.dint
[procesos]: https://github.com/xenano-labs/dinter/releases/download/v2.2.2/Rendimiento-Procesos.dint
[manual]: https://github.com/xenano-labs/dinter/releases/download/v2.2.2/Manual-Puesta-en-Marcha.dint
[ribera]: https://github.com/xenano-labs/dinter/releases/download/v2.2.2/Dossier-Ribera.dint
[energia]: https://github.com/xenano-labs/dinter/releases/download/v2.2.2/Informe-Energia.dint
[ladera]: https://github.com/xenano-labs/dinter/releases/download/v2.2.2/Ladera-Solar.es.dint
[marea]: https://github.com/xenano-labs/dinter/releases/download/v2.2.2/Marea-Norte.es.dint
[marea-pdf]: https://github.com/xenano-labs/dinter/releases/download/dinter-2.1.5-preview/Marea-Norte.es.pdf
[inputs]: https://github.com/xenano-labs/dinter/releases/download/v2.2.2/Inputs.es.dint
