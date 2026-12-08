# Dinter

<img src="Viewer/Assets/Dinter.svg" width="72" height="72" alt="Dinter logo">

**Interactive documents authored by LLMs and software, ready to open offline. · Public beta** &nbsp; [Spanish README](README.es.md)

**Dinter** is the reader for interactive **.dint** documents. The format uses its own binary signature and has a public specification so other readers and authoring tools can implement it.

Dinter is designed so an AI assistant or program can **generate a document directly from data**. That is why authoring uses a JSON manifest with a public schema and a packer, with no dedicated editor. The result is a single .dint file with views, filters, calculations, images and collapsible sections. People can explore it offline in a native viewer without an LLM.

[Install Dinter](#install-and-open-a-document) · [Download the sample document](Examples/ladera-en/Ladera-Solar.en.dint?raw=1) · [Format overview](Spec/FORMAT.en.md)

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

[See the field with an icon, help and a clear button on Windows](docs/screenshots/inputs-en.png)

### Add video to a document

**Add YouTube without hosting files.** In YouTube, select **Share → Copy link**. Give the URL to your assistant and ask it to add a titled `link` block to your `.dint`. Open the link in Dinter, then press **Play** in the official YouTube player. It requires an internet connection. If embedding is unavailable, choose **Open on YouTube**.

**Play an MP4.** Use a `video` block with a direct HTTPS URL to the MP4 file. On Windows and Android, select **Play** to watch it in Dinter. [Authoring examples for images and video](docs/llm.en.md#add-images-and-video)

**Offer an MP4 for offline use.** If you have permission to distribute the file, give the assistant its direct HTTPS URL and its exact size in bytes. Ask it to create a `video` block with `offlineBytes` set to that size (maximum 128 MiB). Dinter shows the size on **Save for offline viewing** before downloading. After saving, choose **Play saved MP4**. YouTube links always use online playback. Include a transcript or packaged audio when the information needs to travel with the document itself.

![Dinter on Windows showing Ladera Solar, with a branded header and an illustration of a solar plant](docs/screenshots/desktop-cover-en.png)

## Try it in two minutes

1. If you're using the installation links below, get the English sample from the [same release](https://github.com/xenano-labs/dinter/releases/tag/beta-0.1.4). If you built the viewer from this revision, download [Ladera Solar (English).dint](Examples/ladera-en/Ladera-Solar.en.dint?raw=1). Both show six fictional solar plant sectors.
2. Open it in Dinter, go to **Production** and select **Under review** under **Status**. The report changes from **776 MWh across 6 sectors** to **223 MWh across 2 sectors**.
3. Sort by production, select both rows and choose **Compare**. Open **Methodology** to see how the total is calculated. You can try these steps offline.

On **Cover**, choose **Play audio** for a short offline description of the illustration with a transcript. In **Video**, use **Save for offline viewing** to save the MDN clip for later, or choose **Play the YouTube example** to try the online player. [MP4 source](https://developer.mozilla.org/shared-assets/videos/flower.mp4)

![The filtered report shows 223 MWh, two matching sectors and comparison controls](docs/screenshots/desktop-filter-en.png)

## Install and open a document

The viewers are free for individuals and organisations, regardless of size or volume. This beta opens the current Dint container and documents created with previous versions.

| Platform | Installation and first launch |
|---|---|
| [Windows x64 installer (.exe)](https://github.com/xenano-labs/dinter/releases/download/beta-0.1.4/Dinter-Windows-x64-Setup.exe) | Run the setup executable and choose **Open document** in Dinter. Windows may show a SmartScreen warning for the unsigned beta installer. |
| [Android installer (.apk)](https://github.com/xenano-labs/dinter/releases/download/beta-0.1.4/Dinter-Android-0.1.4-beta.apk) | Open the APK on a 64-bit device running Android 8 or later. It installs as **Dinter Beta** alongside Dinter. In Dinter Beta, choose **Open document** and select the .dint file as downloaded. |

| Linux | [Download amd64 (.deb)](https://github.com/xenano-labs/dinter/releases/download/beta-0.1.4/Dinter-Linux-amd64.deb) or [download arm64 (.deb)](https://github.com/xenano-labs/dinter/releases/download/beta-0.1.4/Dinter-Linux-arm64.deb). Installation testing on these platforms is pending. |
| macOS | [Download Apple Silicon (.zip)](https://github.com/xenano-labs/dinter/releases/download/beta-0.1.4/Dinter-macOS-Apple-Silicon.zip) or [download Intel (.zip)](https://github.com/xenano-labs/dinter/releases/download/beta-0.1.4/Dinter-macOS-Intel.zip). Device testing and notarisation are pending. |

**iOS and iPadOS** support the new format in the source code. A signed installer for devices is pending.

If your device has no file association yet, start Dinter and use **Open document**. Links and remotely hosted media depend on the device's network connection.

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
