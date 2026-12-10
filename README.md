# Dinter

<img src="Viewer/Assets/Dinter.svg" width="72" height="72" alt="Dinter logo">

**Create, review and share interactive .dint documents.** &nbsp; [Leer en español](README.es.md)

Dinter opens interactive documents offline. On Windows, connect Ollama, OpenAI, Anthropic or Google Gemini to convert HTML, draft in chat and review the result before saving.

## Create and edit on Windows

1. Open a file with **Open HTML** or start from an empty tab. Try the [sample solar maintenance guide](Examples/authoring/guia.html).
2. Select **Connect AI** and choose a provider. Leave **Automatic** selected or refresh the catalogue to pick a model. Ollama lists installed local models. For an online provider, enter its API key. Windows Credential Manager stores it after a successful connection. Attach HTML, TXT, Markdown, CSV, JSON, PNG or JPEG files for context or to include images.
3. Review pages, text and link destinations in **Content**. Try controls and links in **Preview**, or edit the full JSON in **Manifest**.
4. Select **Save .dint**. Dinter validates the document and packages the resources it uses. You can read the saved file without a provider.

The editor ships with the [authoring skill](.agents/skills/dinter-documents/SKILL.md) and [Dint schema](Spec/manifest.schema.json). Sending a request shares the draft and text attachments with your model. Select **Send attached images to the model** when you want a vision-capable model to analyse the attachments. PNG and JPEG files inserted into the document travel with it. For remote images, attach a local copy.

Without a provider you can open and search .dint files, use filters, play packaged resources and import HTML with the local converter. If the connection drops while you edit, you can still save the draft.

[Authoring and CLI guide](docs/llm.en.md) · [Format specification](Spec/FORMAT.en.md)

![Previewing a sample solar guide in the Dinter Windows editor](docs/screenshots/editor-preview-es.png)

## Create with external assistants or from code

Supply the skill and schema to an assistant that can handle your files, or use the CLI to package your own manifest. Any compatible Dinter edition can read the resulting document. [Creation and reading guide](docs/llm.en.md)

### Give your documents a consistent design

Describe your palette, icons and layout rules in the prompt or attach a brand guide. Use the [design template](docs/llm.en.md#create-your-own-design-skill) to reuse the same instructions.

[See the field with an icon, help and a clear button on Windows](docs/screenshots/inputs-en.png)

### Add video to a document

**Add YouTube without hosting files.** In YouTube, select **Share → Copy link**. Give the URL to your assistant and ask it to add a titled `link` block to your `.dint`. Open the link in Dinter, then press **Play** in the official YouTube player. It requires an internet connection. If embedding is unavailable, choose **Open on YouTube**.

**Play an MP4.** Use a `video` block with a direct HTTPS URL to the MP4 file. On Windows and Android, select **Play** to watch it in Dinter. [Authoring examples for images and video](docs/llm.en.md#add-images-and-video)

**Offer an MP4 for offline use.** If you have permission to distribute the file, give the assistant its direct HTTPS URL and its exact size in bytes. Ask it to create a `video` block with `offlineBytes` set to that size (maximum 128 MiB). Dinter shows the size on **Save for offline viewing** before downloading. After saving, choose **Play saved MP4**. YouTube links always use online playback. Include a transcript or packaged audio when the information needs to travel with the document itself.

![Dinter on Windows showing Ladera Solar, with a branded header and an illustration of a solar plant](docs/screenshots/desktop-cover-en.png)

## Installation by platform

| Platform | Edition | Package |
|---|---|---|
| Windows x64 | Assisted editor and offline reader | EXE installer or portable ZIP. Both include .NET. |
| Linux amd64 and arm64 | Reader | DEB package. |
| macOS Intel and Apple Silicon | Reader | ZIP with app bundle. |
| 64-bit Android 8 and later | Reader | Signed beta APK when distributed for that channel. |
| iOS and iPadOS | Reader | Native project to build and sign on a Mac. |

Find available assets under [GitHub Releases](https://github.com/xenano-labs/dinter/releases) and see [build and verification instructions](docs/release.md). To install on Windows, run the installer, choose a folder and open Dinter. The portable ZIP contains an executable you can run after extraction.

## Try it in two minutes

1. Download the sample document [Ladera-Solar.en.dint](Examples/ladera-en/Ladera-Solar.en.dint). It contains data from six fictional solar plant sectors.
2. Open it in Dinter, go to **Production** and select **Under review** under **Status**. The report changes from **776 MWh across 6 sectors** to **223 MWh across 2 sectors**.
3. Sort by production, select both rows and choose **Compare**. Open **Methodology** to see how the total is calculated. You can try these steps offline.

On **Cover**, choose **Play audio** for a short offline description of the illustration with a transcript. In **Video**, use **Save for offline viewing** to save the MDN clip for later, or choose **Play the YouTube example** to try the online player. [MP4 source](https://developer.mozilla.org/shared-assets/videos/flower.mp4)

![The filtered report shows 223 MWh, two matching sectors and comparison controls](docs/screenshots/desktop-filter-en.png)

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
| English | [Download PDF](Examples/marea/en/Marea-Norte.en.pdf?raw=1) · 62,376 bytes | [Download Dinter](Examples/marea/en/Marea-Norte.en.dint?raw=1) · 11,974 bytes |

Both versions use the same [synthetic data generator](Examples/marea/generate.py). These are measured file sizes for this example. Viewer memory has not been measured.

![The three Dinter views and the coverage filtered by family and status](docs/screenshots/marea-filter-en.png)

## Import from HTML

On Windows, **Open HTML** imports supported HTML into native controls and lets you save a .dint file. Custom JavaScript and unsupported HTML behaviour need to be expressed using Dinter's controls.

## Project and licences

- [Build and contribute](CONTRIBUTING.md) · [Report a security issue](SECURITY.md#report-a-security-issue)
- [MPL 2.0](LICENSE) covers the project code, including the machine-readable schema.
- [CC BY 4.0](Spec/LICENSE.md) covers the format documentation.
- The [brand policy](TRADEMARKS.md) covers the name, logo and official releases.
