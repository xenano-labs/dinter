# Dinter

<img src="Viewer/Assets/Dinter.svg" width="72" height="72" alt="Dinter logo">

[Leer en español](README.es.md)

Dinter is a native editor for interactive documents. Create reports, manuals and catalogues readers can navigate, filter and explore. Share the result as a single `.dint` file. Readers can use the included content offline.

## What you can do with the editor

- **Design visually.** Arrange pages and blocks, format text, link sections and apply a theme. Combine text, images and audio in the same document.
- **Present interactive data.** Edit datasets and create tables readers can sort and filter, metrics that recalculate and bar charts.
- **Review before sharing.** Try the interactions in preview, undo or redo edits and recover your last local draft.
- **Combine manual editing and AI.** Open **Editor** from the reader to start a document or edit a file. Ask for ideas, a first draft or specific changes in the same workspace. Review AI proposals before applying them.

On Windows and Linux, the assistant opens alongside the editor when there is room. On Android, switch between **Editor** and **AI** within the same draft. You can edit without setting up a provider. If you connect one, Dinter remembers the model and keeps the key in the system’s secure credential store.

The visual editing, themes and bar charts described here are part of **Dinter 2.2.0**, currently a release candidate. [Visual editing guide](docs/editing.en.md) · [AI authoring guide](docs/llm.en.md)

## Install Dinter

These installers are for the published **2.1.7 Preview**.

| Platform | Download |
|---|---|
| Windows x64 | [EXE installer](https://github.com/xenano-labs/dinter/releases/download/dinter-2.1.7-preview/Dinter-Windows-x64-Setup-2.1.7.exe) |
| Linux | [amd64 DEB](https://github.com/xenano-labs/dinter/releases/download/dinter-2.1.7-preview/Dinter-Linux-amd64.deb) · [arm64 DEB](https://github.com/xenano-labs/dinter/releases/download/dinter-2.1.7-preview/Dinter-Linux-arm64.deb) |
| 64-bit Android 8 and later | [Dinter Preview APK](https://github.com/xenano-labs/dinter/releases/download/dinter-2.1.7-preview/Dinter-Android-preview.apk) · Installs separately from the beta. |

macOS, iOS and iPadOS are in development. [Release notes and checksums](https://github.com/xenano-labs/dinter/releases/tag/dinter-2.1.7-preview) · [Build guide](docs/release.md)

## Try a document

Download [Ladera Solar](https://github.com/xenano-labs/dinter/releases/download/dinter-2.1.5-preview/Ladera-Solar.en.dint) and open it in Dinter 2.1.7. In **Production**, filter by **Under review** to see the total change from 776 to 223 MWh. Select the two rows to compare them.

With a 2.2.0 reader, you can also try the themes and chart in the [Ribera project dossier](Examples/presentacion/Dossier-Ribera.dint). [Example catalogue](Examples/README.md)

## Project and licences

- [Build and contribute](CONTRIBUTING.md) · [Report a security issue](SECURITY.md#report-a-security-issue) · [Format specification](Spec/FORMAT.en.md)
- [MPL 2.0](LICENSE) for the code and schema. [CC BY 4.0](Spec/LICENSE.md) for the format documentation. [Brand policy](TRADEMARKS.md).
