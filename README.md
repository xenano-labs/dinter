# Dinter

<img src="Viewer/Assets/Dinter.svg" width="72" height="72" alt="Dinter logo">

[Leer en español](README.es.md)

Dinter is a native editor for interactive reports, manuals and catalogues. Share the result as a single `.dint` file. Readers can navigate, filter, compare and explore the included content offline.

## Download Dinter 2.2.0 Preview

| Platform | Installer |
|---|---|
| Windows x64 | [EXE installer][windows] · [Portable ZIP][portable] |
| Linux | [amd64 DEB][amd64] · [arm64 DEB][arm64] |
| 64-bit Android 8 and later | [Dinter Preview APK][android]. Updates Preview installations from 2.1.7 onwards and installs separately from the beta. |

[Dinter 2.2.0 Preview release notes][release] · [SHA-256 checksums][checksums] · [Build guide](docs/release.md). macOS, iOS and iPadOS are in development.

## Create and edit your first document

1. Open Dinter and select **Editor** from the reader. Edit the current document or start a draft from an empty tab. You can start without setting up an AI provider.
2. Arrange pages and blocks. Format text, link sections and apply a theme. Add images, audio or data. Create tables readers can filter and sort, metrics that recalculate and bar charts.
3. For help, open **Authoring assistant** on desktop or **AI** on Android. Keep editing while it responds and review proposals before applying them. Dinter remembers the provider and model and keeps the key in the system’s secure credential store.
4. Open **Preview**, try the interactions and select **Save .dint**. You can undo and redo changes or recover your last local draft.

[Visual editing guide](docs/editing.en.md) · [AI authoring guide](docs/llm.en.md)

## Download examples

| Document | What to try | Minimum Dinter version |
|---|---|---|
| [Ladera Solar · .dint][ladera] | Filter plant sectors, compare rows and listen to the included audio. | 2.1.7 |
| [North Marea · .dint][marea] · [Matching PDF][marea-pdf] | Explore and compare 27 construction coverage records. | 2.1.7 |
| [Interactive fields · .dint][inputs] | Try typed inputs, filters, icons and help. | 2.1.7 |
| [Batch tracking · .dint][lotes] | Explore inventory and batch tracking data. | 2.1.7 |
| [Process performance · .dint][procesos] | Review and compare duration measurements. | 2.1.7 |
| [Commissioning manual · .dint][manual] | Follow a checklist and use the troubleshooting tabs. | 2.2.0 |
| [Ribera projects dossier · .dint][ribera] | Filter a project portfolio and explore its metrics and cost chart. | 2.2.0 |
| [Visual energy report · .dint][energia] | Explore a chart with positive, negative and missing values. | 2.2.0 |

[Full catalogue and source files](Examples/README.md)

### Try Ladera Solar in two minutes

Download [Ladera Solar][ladera] and open it in Dinter. In **Production**, select **Under review** under **Status**. The report goes from **776 MWh across 6 sectors** to **223 MWh across 2 sectors**. Sort by production, select both rows and choose **Compare**. Open **Methodology** to see how the total is calculated.

![Filtered Ladera Solar report showing 223 MWh and two matching sectors](docs/screenshots/desktop-filter-en.png)

### Compare the same dossier in PDF and Dinter

**North Marea** presents the same 27 records in the [30-page PDF][marea-pdf] and in [three interactive Dinter views][marea]. In **Coverage**, filter by family or status, sort by limit and compare two records.

[See the comparison in Dinter](docs/screenshots/marea-filter-en.png) · [See the report on Linux](docs/screenshots/linux-filter.png)

## Project and licences

- [Build and contribute](CONTRIBUTING.md) · [Report a security issue](SECURITY.md#report-a-security-issue) · [Format specification](Spec/FORMAT.en.md)
- [MPL 2.0](LICENSE) for the code and schema. [CC BY 4.0](Spec/LICENSE.md) for the format documentation. [Brand policy](TRADEMARKS.md).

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
[ladera]: https://github.com/xenano-labs/dinter/releases/download/dinter-2.1.5-preview/Ladera-Solar.en.dint
[marea]: https://github.com/xenano-labs/dinter/releases/download/dinter-2.1.5-preview/Marea-Norte.en.dint
[marea-pdf]: https://github.com/xenano-labs/dinter/releases/download/dinter-2.1.5-preview/Marea-Norte.en.pdf
[inputs]: https://github.com/xenano-labs/dinter/releases/download/dinter-2.2.0-preview/Inputs.en.dint
