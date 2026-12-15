# Dinter

<img src="Viewer/Assets/Dinter.svg" width="72" height="72" alt="Dinter logo">

[Leer en español](README.es.md)

Dinter is a native editor for interactive reports, manuals and catalogues. Build on the canvas, test the interactions and share a single `.dint` file. Readers can navigate, filter tables, compare records and use embedded content offline.

## Dinter 3 in development

This branch adds local calculations, linked text and charts, visual styles, reading bookmarks and scoped AI edits. Build this branch to use v3 files. Public release 2.2.2 predates this model.

**Start with an agent.** Connect a provider and describe your document. The editor then offers `/infographic`, `/mindmap` and `/interactive`. Review the proposal before applying it. Recipients only need the v3 reader. External agents can use the [authoring guide](.agents/skills/dinter-documents/SKILL.md).

Use the formula builder to test a condition or calculation. Run the publication review to locate unused rules, missing sources and contrast warnings. The [authoring benchmark](Tests/AgentChecks/README.md) includes 30 sample requests. Reading preferences stay on your device. Saving answers and protected notes requires opting in.

Open [Courtyard lights](Examples/v3/Cinema-en.dint) for an infographic, expandable topic map and live simulation. Change attendance from 120 to 100 and return to the opening page. The balance changes from €20 to −€100.

Try the [delivery comparison](Examples/v3/Decision-en.dint), [equipment catalogue](Examples/v3/Catalog-en.dint) or [energy lesson](Examples/ladera/Lesson-en.dint). See the [specification](Spec/FORMAT.en.md) and [SDK](Sdk/README.md).

## Download Dinter 2.2.2 Preview

| Platform | Download |
|---|---|
| Windows x64 | [EXE installer][windows] · [Portable ZIP][portable] |
| Debian-based Linux | [amd64 DEB][amd64] · [arm64 DEB][arm64] |
| 64-bit Android 8 and later | [Dinter Preview APK][android]. Updates Preview installations from 2.1.7 onwards and installs separately from the beta. |

[Release notes][release] · [SHA-256 checksums][checksums] · [Build guide](docs/release.md). macOS, iOS and iPadOS are in development.

## Create a document

1. Select **Editor** from an empty tab to start or open an existing `.dint`. The editor works without setting up AI.
2. On Windows and Linux, place controls from the side toolbox and select them on the canvas to edit their properties. On Android, open **Toolbox**, choose a control and tap a block to edit it. Sections and groups keep their contents visible in the designer.
3. Combine text with searchable and sortable tables, row comparison, input filters, metrics and charts. Import CSV or Excel locally. Add images, link YouTube videos or embed WAV and MP4 for offline playback. Dinter shows the estimated size before embedding media.
4. To ask an agent to design or review the document, open **Authoring assistant**, or **AI** on Android. Attach files to the chat, keep editing and review proposals before applying them. Dinter remembers the provider and model and keeps the key in the system’s secure credential store.
5. Open **Preview**, test the interactions and save the `.dint`. Undo and redo changes or recover your last local draft.

[Editing guide](docs/editing.en.md) · [AI authoring guide](docs/llm.en.md)

## SDK and developer tools

[Download SDK 0.1.0 for Node.js and Python](https://github.com/xenano-labs/dinter/releases/download/sdk-v0.1.0/Dinter-SDK-0.1.0.zip) · [SHA-256](https://github.com/xenano-labs/dinter/releases/download/sdk-v0.1.0/SHA256SUMS.txt)

The [Dinter SDK](Sdk/README.md) reads and writes `.dint` files from Node.js, TypeScript and Python. It includes libraries, packaging and inspection commands, and the v1 and v2 manifest schema. The [.NET CLI](Tool/Program.cs) can also validate documents using the same rules as the reader.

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
[ladera]: https://github.com/xenano-labs/dinter/releases/download/v2.2.2/Ladera-Solar.en.dint
[marea]: https://github.com/xenano-labs/dinter/releases/download/v2.2.2/Marea-Norte.en.dint
[marea-pdf]: https://github.com/xenano-labs/dinter/releases/download/dinter-2.1.5-preview/Marea-Norte.en.pdf
[inputs]: https://github.com/xenano-labs/dinter/releases/download/v2.2.2/Inputs.en.dint
