# Dinter

<img src="Viewer/Assets/Dinter.svg" width="72" height="72" alt="Dinter logo">

[Leer en español](README.es.md)

## Imagine a document you can do more than read.

Create stories readers can explore, lessons that respond to students, manuals that guide, catalogues that adapt and reports that invite experimentation.

Combine words, images, sound, video, data and interaction. Describe what you imagine and let your agent help bring it to life.

Share it all in a single file. Open it, explore it and keep it, even offline.

**Your imagination is the limit.**

You need Dinter to open a `.dint` file. Once installed, you can read and interact without an account, a server or an AI provider. Links to external content still require a connection.

## Download Dinter 3.0.0 Preview

| Platform | Download |
|---|---|
| Windows x64 | [EXE installer][windows] · [Portable ZIP][portable] |
| Debian-based Linux | [amd64 DEB][amd64] · [arm64 DEB][arm64] |
| 64-bit Android 8 or later | [Dinter Preview APK][android] |

The APK updates Dinter Preview from version 2.1.7 onwards and installs separately from the beta. The macOS, iOS and iPadOS apps are in development.

[Release notes][release] · [SHA-256 checksums][checksums] · [Build guide](docs/release.md)

## Six ways to explore a document

Select an image to download the English example. Open the file in Dinter 3.

| Fiction | Education |
|---|---|
| [![The Last Passenger at 23:17](docs/screenshots/collection/Passenger-en.png)][passenger]<br>**[The Last Passenger at 23:17 · .dint][passenger]**<br>Listen to the station, collect two clues and discover three possible endings. | [![Journey through the Solar System](docs/screenshots/collection/Solar-en.png)][solar]<br>**[Journey through the Solar System · .dint][solar]**<br>Explore eight planets, time the journey of light and check your answers. |
| **Cooking** | **Instruction manual** |
| [![My grandmother’s kitchen](docs/screenshots/collection/Kitchen-en.png)][kitchen]<br>**[My grandmother’s kitchen · .dint][kitchen]**<br>Pick the dishes and the number of guests to build your shopping list. | [![Inside the Machine](docs/screenshots/collection/Machine-en.png)][machine]<br>**[Inside the Machine · .dint][machine]**<br>Explore a music box diagram and listen to the test melody. |
| **Catalogue** | **Comparison** |
| [![Habitar · Duna collection](docs/screenshots/collection/Habitat-en.png)][habitat]<br>**[Habitar · Duna collection · .dint][habitat]**<br>Measure the room, configure a sofa and check the fit and price. | [![Lumina Heights](docs/screenshots/insurance-en.png)][insurance]<br>**[Lumina Heights · .dint][insurance]**<br>Simulate a claim and compare four fictional construction insurance quotes. |

[How the examples work and what to try](Examples/collection/README.md) · [SHA-256](Examples/SHA256SUMS.txt)

## From an idea to an interactive document

Start with what you want to tell your readers and what you want them to be able to do.

> Write a short mystery set in a train station. Let the clues the reader finds change the ending.

> Turn these family recipes into a cookbook that adjusts quantities to the number of guests.

> Prepare a lesson on the Solar System with an experiment and a quiz that explains each answer.

### With your favourite agent

Download the [general Dinter skill](Skills/dinter-documents.zip?raw=1) or the [interactive fiction skill](Skills/dinter-relatos.zip?raw=1). A skill gives your agent instructions and examples. Share your idea and any material you want to use. Ask for the validated `.dint` file. Your agent needs to be able to run a packer and return files.

[Use, adapt and share skills](Skills/README.md) · [Authoring guide for agents](.agents/skills/dinter-documents/SKILL.md)

### With Dinter’s assistant

1. **Describe your idea.** Open **Editor**. The first time, set up **AI provider** (under **⋮** on Android). Once connected, open **Authoring assistant** on desktop or **AI** on Android. Write your request, review your attachments and select **Send**.
2. **Explore the proposal.** Select **Preview proposal**. Try the choices, request changes and select **Apply proposal** when you want to add it to your draft.
3. **Make it yours.** Refine the text and layout on the canvas. Open **Preview** to try the document as your readers will experience it.
4. **Share it.** Review any warnings and select **Save .dint** (**Save** on Android). Embed WAV or MP4 files for offline playback.

### With the visual editor

Start from scratch, open an example or continue a draft without configuring AI. Select a block, edit its properties and try the result. You can switch between manual editing and the assistant in the same draft.

[Editing guide](docs/editing.en.md) · [Providers, attachments and privacy](docs/llm.en.md)

## Examples to explore

| Document | What to try |
|---|---|
| [Lumina Heights][insurance] | Compare four quotes, simulate nine types of claims and check the dates. |
| [Courtyard lights][cinema] | Change attendance and ticket price to cover the cost of the screening. |
| [Deliveries][decision] | Set 40 deliveries and a 3-day deadline. Compare the €90 and €110 routes. |
| [Field equipment][catalog] | Request 15 hours of battery life to see why no kit qualifies. |
| [Solar energy][lesson] | Solve the exercise and check your answer by entering 36. |
| [Delivery times][plazos] | Compare two of three options and see the difference in days. |
| [Ladera Solar · .dint][ladera] | Filter plant sectors, compare rows and listen to the included audio. |
| [North Marea · .dint][marea] · [Matching PDF][marea-pdf] | Explore and compare 27 construction coverage records. |
| [Interactive fields · .dint][inputs] | Try typed inputs, filters, icons and help. |
| [Batch tracking · .dint][lotes] | Explore inventory and batch tracking data. |
| [Process performance · .dint][procesos] | Review and compare duration measurements. |
| [Commissioning manual · .dint][manual] | Follow a checklist and use the troubleshooting tabs. |
| [Ribera projects dossier · .dint][ribera] | Filter a project portfolio and explore its metrics and cost chart. |
| [Visual energy report · .dint][energia] | Explore a chart with positive, negative and missing values. |

[Full catalogue · 32 files and their sources](Examples/README.md)

## SDK and developer tools

Generate documents in your application with **.NET 10 and C#**, **Node.js and TypeScript** or **Python**. [SDK 0.3.0](Sdk/README.md) includes all three packages, the schema and examples. In .NET you can build pages, attach media and evaluate rules with Dinter’s own engine.

[Install and try all three languages](Sdk/README.md) · [.NET CLI](Tool/Program.cs) · [Agent authoring benchmark](Tests/AgentChecks/README.md)

The [3.0.0 Preview download][sdk] contains SDK 0.2.0 for Node.js and Python. [Preview SHA-256 checksums][checksums]

## Project and licences

- [Build and contribute](CONTRIBUTING.md) · [Report a security issue](SECURITY.md#report-a-security-issue) · [Format specification](Spec/FORMAT.en.md)
- [MPL 2.0](LICENSE) for the code and schema. [CC BY 4.0](Spec/LICENSE.md) for the format documentation. [Brand policy](TRADEMARKS.md).

[release]: https://github.com/xenano-labs/dinter/releases/tag/v3.0.0
[windows]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Dinter-Windows-x64-Setup-3.0.0.exe
[portable]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Dinter-Windows-x64-portable.zip
[amd64]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Dinter-Linux-amd64.deb
[arm64]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Dinter-Linux-arm64.deb
[android]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Dinter-Android-preview.apk
[checksums]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/SHA256SUMS.txt
[lotes]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Seguimiento-Lotes.dint
[procesos]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Rendimiento-Procesos.dint
[manual]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Manual-Puesta-en-Marcha.dint
[ribera]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Dossier-Ribera.dint
[energia]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Informe-Energia.dint
[ladera]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Ladera-Solar.en.dint
[marea]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Marea-Norte.en.dint
[marea-pdf]: https://github.com/xenano-labs/dinter/releases/download/dinter-2.1.5-preview/Marea-Norte.en.pdf
[inputs]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Inputs.en.dint
[cinema]: https://raw.githubusercontent.com/xenano-labs/dinter/0e239b4d14f5990cde211907db3efb63738217cf/Examples/v3/Cinema-en.dint
[decision]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Decision-en.dint
[catalog]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Catalog-en.dint
[lesson]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Lesson-en.dint
[plazos]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Plazos-de-entrega.dint
[sdk]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Dinter-SDK-0.2.0.zip

[passenger]: https://raw.githubusercontent.com/xenano-labs/dinter/0e239b4d14f5990cde211907db3efb63738217cf/Examples/collection/Passenger-en.dint
[solar]: https://raw.githubusercontent.com/xenano-labs/dinter/0e239b4d14f5990cde211907db3efb63738217cf/Examples/collection/Solar-en.dint
[kitchen]: https://raw.githubusercontent.com/xenano-labs/dinter/0e239b4d14f5990cde211907db3efb63738217cf/Examples/collection/Kitchen-en.dint
[machine]: https://raw.githubusercontent.com/xenano-labs/dinter/0e239b4d14f5990cde211907db3efb63738217cf/Examples/collection/Machine-en.dint
[habitat]: https://raw.githubusercontent.com/xenano-labs/dinter/0e239b4d14f5990cde211907db3efb63738217cf/Examples/collection/Habitat-en.dint
[insurance]: https://raw.githubusercontent.com/xenano-labs/dinter/0e239b4d14f5990cde211907db3efb63738217cf/Examples/insurance/Insurance-en.dint
