# Dinter

<img src="Viewer/Assets/Dinter.svg" width="72" height="72" alt="Dinter logo">

**.dint, the new format for a new era.** &nbsp; [Leer en español](README.es.md)

`.dint` expands what a document can do. Present information clearly and efficiently by giving each idea the form that explains it best. Readers get a richer, more intuitive experience, with interactivity that makes it easier to find, understand and use what they need.

Imagine a story that changes course with each choice, a lesson where exploring is how you learn, or a work project each team can approach with its own questions. Bring text, video, audio and data together to give each idea its own way to reach people.

Dinter gives you the richness of a website without writing code or using an IDE. Share the result as a single attachment, with no servers to deploy or hosting to pay for. Readers can explore the content included in the file offline.

## Installation by platform

Dinter 2.1.7 Preview can create, edit and save documents on Windows, Linux and Android. Choose the package for your platform.

| Platform | Edition and download |
|---|---|
| Windows x64 | [Dinter 2.1.7 EXE installer](https://github.com/xenano-labs/dinter/releases/download/dinter-2.1.7-preview/Dinter-Windows-x64-Setup-2.1.7.exe) |
| Linux | [amd64 DEB](https://github.com/xenano-labs/dinter/releases/download/dinter-2.1.7-preview/Dinter-Linux-amd64.deb) and [arm64 DEB](https://github.com/xenano-labs/dinter/releases/download/dinter-2.1.7-preview/Dinter-Linux-arm64.deb) |
| 64-bit Android 8 and later | [Dinter Preview APK](https://github.com/xenano-labs/dinter/releases/download/dinter-2.1.7-preview/Dinter-Android-preview.apk). Installs separately from the beta. |

On Android, the 2.1.7 Preview installs alongside earlier Previews. Starting with 2.1.7, Preview updates use the same signing certificate. To open a document from another installation, choose it from shared storage or share it with Dinter 2.1.7 Preview.

**macOS, iOS and iPadOS are in development.**

See the [2.1.7 preview release](https://github.com/xenano-labs/dinter/releases/tag/dinter-2.1.7-preview) for the packages and checksums, or follow the [build guide](docs/release.md).

**Dinter 2.2.0 is the release candidate on this branch.** It adds themes, inline links, bar charts and visual editing with undo history. The table above links to the published 2.1.7 Preview. The v2 examples require a reader built from the candidate. [Example catalogue](Examples/README.md) · [Visual editing](docs/editing.en.md)

## Create your first interactive document

1. Connect a provider. On Android, select **AI** in the reader to open the chat in a tab when the connection succeeds. On Windows and Linux, use **AI provider**, then open **AI editor**. If you request a provider change during a response, settings open when it finishes.
2. Describe what you want to create and what readers should be able to do. For example, ask for a production report with a sortable table, a status filter and a total that recalculates when the table is filtered. Use **Attach files** for documents and data, or **Attach images** for pictures. Then select **Send**.
3. Try the interactions in **Preview**. On Android, select **View result** in the chat to open the preview, and find **Content** and **Manifest** in the **⋮** menu. Use **Content** to adjust the draft or **Manifest** to edit the full definition.
4. Select **Save .dint** to validate and package the document. Share the file so recipients can explore it in Dinter without connecting an AI provider.

The [authoring guide](docs/llm.en.md) explains how to connect Ollama, OpenAI, Anthropic or Google Gemini and how to use attachments. The editor includes the [authoring skill](.agents/skills/dinter-documents/SKILL.md) and the [Dint schema](Spec/manifest.schema.json).

## Try it in two minutes

1. Download the interactive report [Ladera-Solar.en.dint][ladera-solar-download]. It contains data from six fictional solar plant sectors.
2. Open it in Dinter, go to **Production** and select **Under review** under **Status**. The report changes from **776 MWh across 6 sectors** to **223 MWh across 2 sectors**.
3. Sort by production, select both rows and choose **Compare**. Open **Methodology** to see how the total is calculated. You can try these steps offline.

![The filtered report shows 223 MWh, two matching sectors and comparison controls](docs/screenshots/desktop-filter-en.png)

## Create with external assistants or from code

Supply the skill and schema to an assistant that can handle your files, or use the CLI to package your own manifest. Any compatible Dinter edition can read the resulting document. [Creation and reading guide](docs/llm.en.md) · [Format specification](Spec/FORMAT.en.md)

### Give your documents a consistent design

Describe your palette, icons and layout rules in the prompt or attach a brand guide. Use the [design template](docs/llm.en.md#create-your-own-design-skill) to reuse the same instructions.

[See the field with an icon, help and a clear button on Windows](docs/screenshots/inputs-en.png)

### Add video to a document

**Add YouTube without hosting files.** In YouTube, select **Share → Copy link**. Give the URL to your assistant and ask it to add a titled `link` block to your `.dint`. Open the link in Dinter, then press **Play** in the official YouTube player. It requires an internet connection. If embedding is unavailable, choose **Open on YouTube**.

**Play an MP4.** Use a `video` block with a direct HTTPS URL to the MP4 file. On Windows and Android, select **Play** to watch it in Dinter. [Authoring examples for images and video](docs/llm.en.md#add-images-and-video)

**Offer an MP4 for offline use.** If you have permission to distribute the file, give the assistant its direct HTTPS URL and its exact size in bytes. Ask it to create a `video` block with `offlineBytes` set to that size (maximum 128 MiB). Dinter shows the size on **Save for offline viewing** before downloading. After saving, choose **Play saved MP4**. YouTube links always use online playback. Include a transcript or packaged audio when the information needs to travel with the document itself.

![Dinter on Windows showing Ladera Solar, with a branded header and an illustration of a solar plant](docs/screenshots/desktop-cover-en.png)

## Explore audio and video in the example

On **Cover**, choose **Play audio** for a short offline description of the illustration with a transcript. In **Video**, use **Save for offline viewing** to save the MDN clip for later, or choose **Play the YouTube example** to try the online player. [MP4 source](https://developer.mozilla.org/shared-assets/videos/flower.mp4)

## Read the report at your own pace

| Use case | What the reader can do |
|---|---|
| Monthly report | Filter and sort a table and see metrics update for the matching rows. |
| Catalogue or comparison | Search for entries, inspect an individual record and compare selected rows. |
| Guide or reference | Explore chapters, tabs, disclosures, illustrations and links. |
| Page-preserving publication | Browse the index and jump to a highlighted text match while retaining the original page layout. |

Interactive documents use a data model and native controls. Features depend on how a particular file was authored and which viewer opens it.

### From 30 printed pages to three views

A printed 30-page report can become three views: **Overview**, **Explore the data** and **Methodology**. A reader can filter a shared table and open details when needed. This is an example of reducing what the reader has to read in sequence. The achievable reduction depends on the report.

**Page count, disk size and memory use are separate measures.** The English Ladera Solar file holds three report views, a video demonstration, six data rows and an embedded illustration. The MP4 is retrieved separately when the reader plays it. A text-heavy PDF may be smaller than a Dinter document with substantial imagery. Compare equivalent information and media quality, measuring file size and viewer memory use separately.

### Compare the same synthetic dossier

**North Marea** is a fictional construction coverage dossier modelled as a traditional dossier with a cover, a summary, 27 coverage records and methodology. Its Dinter edition presents the same 27 records in **three views**. Use **Coverage** to filter by family or status, sort by limit and compare two records.

| Language | PDF · 30 pages | Dinter · 3 interactive views |
|---|---|---|
| English | [Download PDF][marea-norte-pdf] · 62,376 bytes | [Download Dinter][marea-norte-dint] · 11,974 bytes |

[ladera-solar-download]: https://github.com/xenano-labs/dinter/releases/download/dinter-2.1.5-preview/Ladera-Solar.en.dint
[marea-norte-pdf]: https://github.com/xenano-labs/dinter/releases/download/dinter-2.1.5-preview/Marea-Norte.en.pdf
[marea-norte-dint]: https://github.com/xenano-labs/dinter/releases/download/dinter-2.1.5-preview/Marea-Norte.en.dint

Both versions use the same [synthetic data generator](Examples/marea/generate.py). These are measured file sizes for this example. Viewer memory has not been measured.

![The three Dinter views and the coverage filtered by family and status](docs/screenshots/marea-filter-en.png)

## Import from HTML

To reuse content you already have in HTML, select **Open HTML** in Windows and save it as a `.dint` file. Dinter converts supported content into native controls. You can rebuild interactions that rely on JavaScript using Dinter's controls. [Download the Spanish HTML sample](https://github.com/xenano-labs/dinter/releases/download/dinter-2.1.5-preview/guia.html)

## Project and licences

- [Build and contribute](CONTRIBUTING.md) · [Report a security issue](SECURITY.md#report-a-security-issue)
- [MPL 2.0](LICENSE) covers the project code, including the machine-readable schema.
- [CC BY 4.0](Spec/LICENSE.md) covers the format documentation.
- The [brand policy](TRADEMARKS.md) covers the name, logo and official releases.
