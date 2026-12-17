# Dinter

<img src="Viewer/Assets/Dinter.svg" width="72" height="72" alt="Dinter logo">

[Leer en español](README.es.md)

## Imagine a document you can do more than read.

Create stories readers can explore, lessons that respond to students, manuals that guide, catalogues that adapt and reports that invite experimentation.

Combine words, images, sound, video, data and interaction. Describe what you imagine and let your agent help bring it to life.

Share it all in a single file. Open it, explore it and keep it, even offline.

**Your imagination is the limit.**

You need Dinter to open a `.dint` file. Once installed, you can read and interact without an account, a server or an AI provider. Links to external content still require a connection.

### Reading without scripts

A `.dint` describes content and interactions. Dinter interprets bounded rules and calculations without running scripts, macros or programs supplied by the author. It validates the document structure and limits resource sizes. You can explore embedded content offline.

External links and hosted video may contact third parties. Dinter shows the destination before opening a web link and blocks direct links to common program and script extensions. A site may redirect you or serve a different download. Only open destinations you trust. [More about security](SECURITY.md)

## Download Dinter

| Platform | Download |
|---|---|
| Windows x64 | [EXE installer][windows] · [Portable ZIP][portable] |
| Debian-based Linux | [amd64 DEB][amd64] · [arm64 DEB][arm64] |
| 64-bit Android 8 or later | [Dinter APK][android] |

The APK updates Dinter from version 2.1.7 onwards and installs separately from the beta. The macOS, iOS and iPadOS apps are in development.

[Release notes][release] · [SHA-256 checksums][checksums] · [Build guide](docs/release.md)

**[Changelog](CHANGELOG.md)** · The assistant uses attachments when revising interactive or long documents. The editor preserves notes and links when you correct typos. When you switch documents or providers, you choose again whether to share images.

## What would you like to make?

**Describe what you imagine and bring the material you want to use.** A short request lets the agent choose a layout. Give it precise directions when you already know how the piece should unfold. A [skill](Skills/README.md) collects guidance and examples you can adapt, share or write yourself.

| What you could ask an agent | What you can open |
|---|---|
| “Here’s my manuscript. Keep every word. Let me hear the piano when Elena does. The story should work in silence too.” | [Las cosas que dejamos encendidas · short novel in Spanish][encendidas]. Eleven chapters with optional notes and sound. Requires Dinter 3.1 or later. |
| “Write a mystery set in a station. Let the clues I find change the ending.” | [The Last Passenger at 23:17 · adventure][passenger]. Three possible endings. |
| “Use this budget to pitch a project to the council. I want to change the attendance estimate during the meeting.” | [A library in the square · presentation][plaza]. Change Friday visits from 18 to 12 and watch the cost per visit rise from €4 to €6. |
| “Turn my notes into a lesson. Give students a chance to experiment before you reveal the answer.” | [Journey through the Solar System · lesson][solar]. Explore eight planets, time the journey of light and check your answers. |

These are sample briefs. The novel was composed and packaged directly from its manuscript with a script. The prompt above illustrates the intended result. You choose what to preserve, what the agent can invent and which files it may use. Results depend on the material and on what the agent and reader support. Reading the finished document requires no further calls to the agent.

**In the reader**, open the contents with **☰**, adjust the appearance with **Aa** and find bookmarks, export and privacy under **···**. On desktop, **F11** hides the controls and **Esc** brings them back. In the novel, select underlined words to open notes in place. The speaker only appears on pages with available sound cues. Enable it for optional sound.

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

## From your ideas and files to an interactive document

**Start with a blank page or years of work.** Share your originals and tell your agent what readers should be able to do. If you have a script, decide what to **preserve** word for word, what to **adapt** and where the agent can **create** something new.

### Direct your own work

> **Scene 4 · Kitchen, dusk.** Keep the dialogue from my manuscript. When Elena opens the drawer, play the attached recording once if the reader has enabled sound. Put the photograph after the last line. Leave the following chapter silent.

### Specify the design and refine it

> Turn this spreadsheet and my photographs into an annual report. Give the cover a deep red background with white text. On wide screens, place the figures on the left and the commentary on the right. Stack them on a phone.

Review the proposal and ask for a specific change such as “Keep the cover and figures. Shorten only the commentary.” You can also adjust the layout and wording in the editor, preview the result and save your own version.

If you often work this way, [create your own skill](Skills/README.md) with your editorial rules and examples. Use it with an agent that supports skills, or paste your instructions into the chat.

### Transform materials you already have

> Turn these four PDF quotes and my spreadsheet into a comparison. Let me change the claim amount, see the differences and find the page behind each condition.

> Bring together my grandmother’s recipes, her photos and recordings of her voice. Keep her words. Adjust quantities and the shopping list when I change the number of guests.

> Use my slides and the experiment video to build a lesson. Ask students to predict the result before watching it and explain each answer.

### Or start with a single sentence

> Invent a mystery set in a train station. Let the clues readers discover change the ending.

Dinter’s assistant can extract text from searchable PDFs, Word (.docx), PowerPoint (.pptx), Excel, HTML, Markdown, TXT and CSV files, among other formats. You can embed PNG and JPEG images, PCM WAV audio and MP4 video. [Supported formats, limits and what your provider receives](docs/llm.en.md)

### In the editor

Choose **AI provider** to connect a local model through Ollama or LM Studio, use OpenAI, Anthropic, Google Gemini, OpenRouter, DeepSeek, Mistral AI, Qwen, Kimi, Groq, xAI or OpenCode Console, or connect an OpenAI-compatible server using Chat Completions or Responses.

See the [connection guide](docs/llm.en.md#providers). Review the assistant’s proposal, edit it and save the `.dint` in Dinter.

### With your favourite agent

Already using **Codex, OpenCode, Claude Code, OpenClaw or Hermes Agent**? [Install a skill in your agent](Skills/README.md#installation) and work in the folder containing your materials. Open and edit the result in Dinter without configuring another provider.

Choose a skill, supply your materials and request the document. Each downloadable skill includes the Python packer and schema. The agent needs to be able to run a packer and return files.

> Create and check the document using these materials. Attach the `.dint`. If the chat blocks that extension, send a ZIP containing the `.dint` right away.

If the agent sends a ZIP with a single `.dint` at its root, select the ZIP in **Open document**. Dinter opens it without extracting files to disk.

- [Creative direction](https://github.com/xenano-labs/dinter/releases/latest/download/dinter-direccion-creativa.zip) for your originals, stage directions and media.
- [General authoring](https://github.com/xenano-labs/dinter/releases/latest/download/dinter-documents.zip) to create and review any document.
- [Interactive fiction](https://github.com/xenano-labs/dinter/releases/latest/download/dinter-relatos.zip) for continuous reading, enriched fiction or branching stories.

[Use, adapt and share skills](Skills/README.md) · [Authoring guide for agents](.agents/skills/dinter-documents/SKILL.md)

**Keep your wording.** In Dinter’s assistant, start with `/preserve` to protect the text of an attachment for this request. In a script, mark the passages that must stay verbatim with `[[literal]]` and `[[/literal]]`. The provider receives the extracted text. [How preservation works](docs/llm.en.md)

### With Dinter’s assistant

1. **Share your materials or idea.** Open **Editor**. The first time, set up **AI provider** (under **⋮** on Android). Once connected, open **Authoring assistant** on desktop or **AI** on Android. Write your request, review your attachments and select **Send**.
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

Generate documents in your application with **.NET 10 and C#**, **Node.js and TypeScript** or **Python**. [SDK](Sdk/README.md) includes all three packages, the schema and examples. In .NET you can build pages, attach media and evaluate rules with Dinter’s own engine.

[Install and try all three languages](Sdk/README.md) · [.NET CLI](Tool/Program.cs) · [Agent authoring benchmark](Tests/AgentChecks/README.md)

**[Download SDK for all three languages][sdk]** · [SHA-256][checksums]

[.NET (ZIP)](https://github.com/xenano-labs/dinter/releases/latest/download/Dinter-NuGet.zip) · [Node.js](https://github.com/xenano-labs/dinter/releases/latest/download/Dinter-Node.tgz) · [Python (ZIP)](https://github.com/xenano-labs/dinter/releases/latest/download/Dinter-Python.zip) · [Python source](https://github.com/xenano-labs/dinter/releases/latest/download/Dinter-Python-source.tar.gz)

## Project and licences

- [Build and contribute](CONTRIBUTING.md) · [Report a security issue](SECURITY.md#report-a-security-issue) · [Format specification](Spec/FORMAT.en.md)
- [MPL 2.0](LICENSE) for the code and schema. [CC BY 4.0](Spec/LICENSE.md) for the format documentation. [Brand policy](TRADEMARKS.md).

[release]: https://github.com/xenano-labs/dinter/releases/latest
[windows]: https://github.com/xenano-labs/dinter/releases/latest/download/Dinter-Windows-x64-Setup.exe
[portable]: https://github.com/xenano-labs/dinter/releases/latest/download/Dinter-Windows-x64-portable.zip
[amd64]: https://github.com/xenano-labs/dinter/releases/latest/download/Dinter-Linux-amd64.deb
[arm64]: https://github.com/xenano-labs/dinter/releases/latest/download/Dinter-Linux-arm64.deb
[android]: https://github.com/xenano-labs/dinter/releases/latest/download/Dinter-Android.apk
[checksums]: https://github.com/xenano-labs/dinter/releases/latest/download/Dinter-SHA256.txt
[lotes]: https://github.com/xenano-labs/dinter/releases/latest/download/Seguimiento-Lotes.dint
[procesos]: https://github.com/xenano-labs/dinter/releases/latest/download/Rendimiento-Procesos.dint
[manual]: https://github.com/xenano-labs/dinter/releases/latest/download/Manual-Puesta-en-Marcha.dint
[ribera]: https://github.com/xenano-labs/dinter/releases/latest/download/Dossier-Ribera.dint
[energia]: https://github.com/xenano-labs/dinter/releases/latest/download/Informe-Energia.dint
[ladera]: https://github.com/xenano-labs/dinter/releases/latest/download/Ladera-Solar.en.dint
[marea]: https://github.com/xenano-labs/dinter/releases/latest/download/Marea-Norte.en.dint
[marea-pdf]: https://github.com/xenano-labs/dinter/releases/latest/download/Marea-Norte.en.pdf
[inputs]: https://github.com/xenano-labs/dinter/releases/latest/download/Inputs.en.dint
[cinema]: https://github.com/xenano-labs/dinter/releases/latest/download/Cinema-en.dint
[decision]: https://github.com/xenano-labs/dinter/releases/latest/download/Decision-en.dint
[catalog]: https://github.com/xenano-labs/dinter/releases/latest/download/Catalog-en.dint
[lesson]: https://github.com/xenano-labs/dinter/releases/latest/download/Lesson-en.dint
[plazos]: https://github.com/xenano-labs/dinter/releases/latest/download/Plazos-de-entrega.dint
[sdk]: https://github.com/xenano-labs/dinter/releases/latest/download/Dinter-SDK.zip

[passenger]: https://github.com/xenano-labs/dinter/releases/latest/download/Passenger-en.dint
[solar]: https://github.com/xenano-labs/dinter/releases/latest/download/Solar-en.dint
[kitchen]: https://github.com/xenano-labs/dinter/releases/latest/download/Kitchen-en.dint
[machine]: https://github.com/xenano-labs/dinter/releases/latest/download/Machine-en.dint
[habitat]: https://github.com/xenano-labs/dinter/releases/latest/download/Habitat-en.dint
[insurance]: https://github.com/xenano-labs/dinter/releases/latest/download/Insurance-en.dint

[encendidas]: https://github.com/xenano-labs/dinter/releases/latest/download/Encendidas-es.dint
[plaza]: https://github.com/xenano-labs/dinter/releases/latest/download/Plaza-en.dint
