# Dinter 3

<img src="Viewer/Assets/Dinter.svg" width="72" height="72" alt="Dinter logo">

[Leer en español](README.es.md)

**Create a document your readers can explore offline.** Tell an agent what you want to explain, add your data and review the proposal in Dinter. Share a single `.dint` file containing the text, images, audio, video and calculation rules.

Readers need Dinter. Once installed, they can compare options, change numbers and see the conclusions update without an account, a server or an AI provider. Links to external content still require a connection.

## Download Dinter 3.0.0 Preview

| Platform | Download |
|---|---|
| Windows x64 | [EXE installer][windows] · [Portable ZIP][portable] |
| Debian-based Linux | [amd64 DEB][amd64] · [arm64 DEB][arm64] |
| 64-bit Android 8 or later | [Dinter Preview APK][android] |

The APK updates Dinter Preview from version 2.1.7 onwards and installs separately from the beta. The macOS, iOS and iPadOS apps are in development.

[Release notes][release] · [SHA-256 checksums][checksums] · [Build guide](docs/release.md)

## Which insurance quote covers the project through completion?

**[Download Lumina Heights · .dint][insurance]** and open it in Dinter 3. Zenvora costs €250 less than Talvén, but cover ends 61 days before construction finishes. Change the completion date in **Schedule** to see which quotes need an extension.

[![Four construction insurance quotes in Dinter with premiums, dates, scores and deductibles](docs/screenshots/insurance-en.png)][insurance]

Select **Simulate a claim**. For €50,000 of water damage, deductibles range from €400 to €7,500. Change the amount or cause and compare the results. In **Follow-up**, select questions to include in a draft enquiry.

The project, companies, amounts and terms are fictional. [View data and formulas](Examples/insurance/Insurance-en.json) · [Verify the download](Examples/SHA256SUMS.txt)

## Create your first document

> Create a .dint from these four insurance quotes. Let me compare cover and see how much I would pay if I made a claim or construction ran late.

1. Open **Editor** and select **Assistant** on desktop or **AI** on Android. Connect a model from Ollama, OpenAI, Anthropic or Google Gemini. Paste text or data and attach any files you need. You can start with just a message.
2. With a provider connected, use `/infographic` for a visual summary, `/mindmap` for an expandable topic map or `/interactive` for a simulation. Check what you'll share with the provider and select **Send**.
3. Select **Preview proposal** and decide whether to apply it. Adjust the layout on the canvas, request changes to a section or test the formulas. You can also edit manually without configuring AI.
4. Test the controls in **Preview** and review the publication warnings. Select **Save .dint** and share the file. Embed WAV or MP4 files for offline playback.

Dinter remembers reading preferences on your device. You can export bookmarks and choose whether to save answers. On Windows and Android you can also save encrypted notes.

[Editing guide](docs/editing.en.md) · [Providers, attachments and privacy](docs/llm.en.md) · [Instructions for external agents](.agents/skills/dinter-documents/SKILL.md)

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

[Full catalogue · 22 files and their sources](Examples/README.md)

## SDK and developer tools

[Download SDK 0.2.0 for Node.js and Python][sdk] · [SHA-256 checksums][checksums] · [SDK documentation](Sdk/README.md)

Create, read and inspect `.dint` files in JavaScript, TypeScript or Python. The SDK includes the v1, v2 and v3 schema, worked examples and a formula builder. Use the [.NET CLI](Tool/Program.cs) to test scenarios with `dinter evaluate` and check a document before delivery with `dinter review`. [Agent authoring benchmark](Tests/AgentChecks/README.md)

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
[cinema]: https://raw.githubusercontent.com/xenano-labs/dinter/1660087d5dc0294c994f89475938b0213bffd771/Examples/v3/Cinema-en.dint
[decision]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Decision-en.dint
[catalog]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Catalog-en.dint
[lesson]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Lesson-en.dint
[plazos]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Plazos-de-entrega.dint
[sdk]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Dinter-SDK-0.2.0.zip

[insurance]: https://raw.githubusercontent.com/xenano-labs/dinter/1660087d5dc0294c994f89475938b0213bffd771/Examples/insurance/Insurance-en.dint
