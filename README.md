# Dinter

<img src="Viewer/Assets/Dinter.svg" width="72" height="72" alt="Dinter logo">

**Interactive documents authored by LLMs and software, ready to open offline. · Public beta** &nbsp; [Leer en español](README.es.md)

**Dinter** is the reader for **.dint** interactive documents. The updated reader also opens existing .dinter files. Opening .dint requires a release of the reader that supports this extension.

Dinter is designed so an AI assistant or program can **generate a document directly from data**. That is why authoring uses a JSON manifest with a public schema and a packer, with no dedicated editor. The result is a single .dint file with views, filters, calculations, images and collapsible sections. People can explore it offline in a native viewer without an LLM.

[Download a viewer](https://github.com/xenano-labs/dinter/releases) · [Download the sample document](Examples/ladera-en/Ladera-Solar.en.dint?raw=1) · [Format specification](Spec/FORMAT.en.md)

Use the language control in the reader header to switch the interface between English, Spanish and the system language. The document text remains in the language supplied by its author.

## Use Dinter with an LLM

1. **Give it the format.** Share the [v1 JSON Schema](Spec/manifest.schema.json), a [sample manifest](Examples/ladera-en/manifest.json) and your data.
2. **Ask it to create the document.** If it can use the CLI, have it package and validate the .dint before attaching it. If it only returns text, ask for the JSON manifest and the assets you need to supply.
3. **To read a document, give it the file or its JSON.** An assistant with file access and the CLI can inspect interactive Dinter v1 files. If the platform rejects the attachment, give it the exported JSON.

**Does the extension need to be registered?** No. You can create, share and open .dint files without registration. File association is handled by each operating system. Registering a media type with IANA is a separate step and does not teach an assistant to read the format.

**[LLM authoring and reading guide](docs/llm.en.md)** · [Integration index](llms.txt)

### Give your documents a consistent design

In Codex, open this repository as a project and ask **`Use $dinter-documents`**. The skill helps the agent design the reading experience and combine forms, filters, metrics, comparisons and media. For example, it can pair a field with an icon, inline help and a clear button with a total that recalculates as the reader types. [View the manifest](Examples/inputs/manifest.en.json) · [Download the sample for a viewer that supports `input`](Examples/inputs/Inputs.en.dint?raw=1)

To reuse your design across reports, create **`.agents/skills/my-dinter-design/SKILL.md`** in the root of the project you open in Codex. Write down your palette, icons and layout rules. Start a new chat in that project and ask **`Use $dinter-documents and $my-dinter-design`**. If your assistant only accepts attachments, share the `SKILL.md`, schema and a sample manifest. [Copy-ready template and full instructions](docs/llm.en.md#create-your-own-design-skill)

[See the field with an icon, help and a clear button on Android](docs/screenshots/android-inputs-es.png) · [See the same report in English on Windows](docs/screenshots/inputs-en.png)

**Images and video.** Ask the assistant to package PNG or JPEG images and add a native video block pointing to a direct HTTPS MP4. Images travel inside the document and open offline. Windows and Android have in-document playback when connected. The Linux, macOS and iOS viewers open the video via an external link. [Authoring examples for images and video](docs/llm.en.md#add-images-and-video)

![Dinter on Windows showing Ladera Solar, with a branded header and an illustration of a solar plant](docs/screenshots/desktop-cover-en.png)

## Try it in two minutes

1. Install the viewer from the table below and download [Ladera Solar (English).dint](Examples/ladera-en/Ladera-Solar.en.dint?raw=1), a report about six fictional solar plant sectors.
2. Open it in Dinter, go to **Production** and select **Under review** under **Status**. The report changes from **776 MWh across 6 sectors** to **223 MWh across 2 sectors**.
3. Sort by production, select both rows and choose **Compare**. Open **Methodology** to see how the total is calculated. You can try these steps offline.

On **Cover**, choose **Play audio** for a short offline description of the illustration with a transcript. With an internet connection, open **Video** to play the MDN demonstration clip. [MP4 source](https://developer.mozilla.org/shared-assets/videos/flower.mp4)

![The filtered report shows 223 MWh, two matching sectors and comparison controls](docs/screenshots/desktop-filter-en.png)

<details>
<summary>See the same report on Android and Linux</summary>

| Android | Linux |
|---|---|
| <img src="docs/screenshots/android-reader-es.png" width="240" alt="Android showing two filtered sectors and 223 MWh"> | <img src="docs/screenshots/linux-filter.png" width="620" alt="Ubuntu showing the same filter and recalculated indicators"> |

</details>

## Install and open a document

Get the file for your device from [GitHub Releases](https://github.com/xenano-labs/dinter/releases). The viewers are free for individuals and organisations, regardless of size or volume.

| Platform | Installation and first launch | Verification |
|---|---|---|
| Windows x64 | Run **Dinter-Windows-x64-Setup.exe**. Double-click a .dint file or use **Open document**. | Both document modes were exercised in automated Windows viewer tests. |
| Android | Open the APK on a 64-bit device running Android 8 or later. If Android asks, allow installs from the app that opened the APK. In Dinter, choose **Open document**. | Tested on Android 16 in airplane mode. A user also confirmed the APK worked on their device. |
| Linux | On Debian or Ubuntu, use your package installer to install the .deb for amd64 or arm64. From a terminal, use **sudo apt install ./Dinter-Linux-amd64.deb**, replacing the filename if you use ARM64. | The viewer was run from an extracted x64 package in Ubuntu. A full installer test is pending for both architectures. |
| macOS | Download the ZIP for Apple Silicon or Intel, extract it, and move **Dinter.app** to **Applications**. | Cross-built preview bundles. Launch on macOS and Apple notarisation are pending. |
| iOS and iPadOS | The [iOS project](iOS/README.md) is available for building on a Mac. | The managed code builds. A signed installer and device tests are pending. |

If your device has no file association yet, start Dinter and use **Open document**. The sample is available in [English](Examples/ladera-en/Ladera-Solar.en.dint?raw=1) and [Spanish](Examples/ladera/Ladera-Solar.dint?raw=1). Links and remotely hosted media depend on the device's network connection.

## Read the report at your own pace

| Use case | What the reader can do |
|---|---|
| Monthly report | Filter and sort a table and see metrics update for the matching rows. |
| Catalogue or comparison | Search for entries, inspect an individual record and compare selected rows. |
| Guide or reference | Explore chapters, tabs, disclosures, illustrations and links. |
| Page-preserving publication | Browse the index and jump to a highlighted text match while retaining the original page layout. |

Interactive documents use a data model and native controls. The fixed-page mode retains the appearance of an original publication and adds index and search. Features depend on how a particular file was authored and which viewer opens it.

### From 30 printed pages to three views

A printed 30-page report can become three views: **Overview**, **Explore the data** and **Methodology**. A reader can filter a shared table and open details when needed. This is an example of reducing what the reader has to read in sequence. The achievable reduction depends on the report.

**Page count, disk size and memory use are separate measures.** The English Ladera Solar file holds three report views, a video demonstration, six data rows and an embedded illustration. The MP4 is retrieved separately when the reader plays it. A text-heavy PDF may be smaller than a Dinter document with substantial imagery. Compare equivalent information and media quality, measuring file size and viewer memory use separately.

### Compare the same synthetic dossier

**North Marea** is a fictional construction coverage dossier modelled as a traditional dossier with a cover, a summary, 27 coverage records and methodology. Its Dinter edition presents the same 27 records in **three views**. Use **Coverage** to filter by family or status, sort by limit and compare two records.

| Language | PDF · 30 pages | Dinter · 3 interactive views |
|---|---|---|
| English | [Download PDF](Examples/marea/en/Marea-Norte.en.pdf?raw=1) · 62,376 bytes | [Download Dinter](Examples/marea/en/Marea-Norte.en.dint?raw=1) · 11,599 bytes |
| Spanish | [Download PDF](Examples/marea/es/Marea-Norte.es.pdf?raw=1) · 62,956 bytes | [Download Dinter](Examples/marea/es/Marea-Norte.es.dint?raw=1) · 11,719 bytes |

Both versions use the same [synthetic data generator](Examples/marea/generate.py). These are measured file sizes for this example. Viewer memory has not been measured.

![The three Dinter views and the coverage filtered by family and status](docs/screenshots/marea-filter-en.png)

## Import from HTML

On Windows, **Open HTML** imports supported HTML into native controls and lets you save a .dint file. Custom JavaScript and unsupported HTML behaviour need to be expressed using Dinter's controls.

## Project and licences

- [Build and contribute](CONTRIBUTING.md) · [Report a security issue](SECURITY.md)
- [MPL 2.0](LICENSE) covers the project code, including the machine-readable schema.
- [CC BY 4.0](Spec/LICENSE.md) covers the format documentation.
- The [brand policy](TRADEMARKS.md) covers the name, logo and official releases.
