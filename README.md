# Dinter

**Open, interactive documents you can use offline. · Public beta** &nbsp; [Leer en español](README.es.md)

Dinter is a file format and a native viewer for reports, catalogues and guides that people need to explore. A single .dinter file can bring together an illustrated cover, searchable data, filters, comparisons and collapsible sections. Share the file and let people explore it on their device. Reading local content requires no account, subscription or cloud service.

[Download a viewer](https://github.com/xenano-labs/dinter/releases) · [Download the sample document](Examples/ladera-en/Ladera-Solar.en.dinter?raw=1) · [Format specification](Spec/FORMAT.en.md)

![Dinter on Windows showing Ladera Solar, with a branded header and an illustration of a solar plant](docs/screenshots/desktop-cover-en.png)

## Try it in two minutes

1. Install the viewer from the table below and download [Ladera Solar (English).dinter](Examples/ladera-en/Ladera-Solar.en.dinter?raw=1), a report about six fictional solar plant sectors.
2. Open it in Dinter, go to **Production** and select **Under review** under **Status**. The report changes from **776 MWh across 6 sectors** to **223 MWh across 2 sectors**.
3. Sort by production, select both rows and choose **Compare**. Open **Methodology** to see how the total is calculated. You can try these steps offline.

![The filtered report shows 223 MWh, two matching sectors and comparison controls](docs/screenshots/desktop-filter-en.png)

<details>
<summary>See the same report on Android and Linux</summary>

| Android | Linux |
|---|---|
| <img src="docs/screenshots/android-filter.png" width="240" alt="Android showing two filtered sectors and 223 MWh"> | <img src="docs/screenshots/linux-filter.png" width="620" alt="Ubuntu showing the same filter and recalculated indicators"> |

</details>

## Install and open a document

Get the file for your device from [GitHub Releases](https://github.com/xenano-labs/dinter/releases). The viewers are free for individuals and organisations, regardless of size or volume.

| Platform | Installation and first launch | Verification |
|---|---|---|
| Windows x64 | Run **Instalar-Dinter-2.0.exe**. Double-click a .dinter file or use **Open document**. | Both document modes were exercised in automated Windows viewer tests. |
| Android | Open the APK on a 64-bit device running Android 8 or later. If Android asks, allow installs from the app that opened the APK. In Dinter, choose **Open document**. | Tested on Android 16 in airplane mode. A user also confirmed the APK worked on their device. |
| Linux | On Debian or Ubuntu, use your package installer to install the .deb for amd64 or arm64. From a terminal, use **sudo apt install ./Dinter-Linux-amd64.deb**, replacing the filename if you use ARM64. | The viewer was run from an extracted x64 package in Ubuntu. A full installer test is pending for both architectures. |
| macOS | Download the ZIP for Apple Silicon or Intel, extract it, and move **Dinter.app** to **Applications**. | Cross-built preview bundles. Launch on macOS and Apple notarisation are pending. |
| iOS and iPadOS | The [iOS project](iOS/README.md) is available for building on a Mac. | The managed code builds. A signed installer and device tests are pending. |

If your device has no file association yet, start Dinter and use **Open document**. The sample is available in [English](Examples/ladera-en/Ladera-Solar.en.dinter?raw=1) and [Spanish](Examples/ladera/Ladera-Solar.dinter?raw=1). Links and remotely hosted media depend on the device's network connection.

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

**Page count, disk size and memory use are separate measures.** The Spanish Ladera Solar sample holds three views, six data rows and one embedded illustration in **10,799 bytes**. That is the size of this particular file. A text-heavy PDF may be smaller than a Dinter document with substantial imagery. Compare equivalent information and media quality, measuring file size and viewer memory use separately.

### Compare the same synthetic dossier

**North Marea** is a fictional construction coverage dossier modelled as a traditional dossier with a cover, a summary, 27 coverage records and methodology. Its Dinter edition presents the same 27 records in **three views**. Use **Coverage** to filter by family or status, sort by limit and compare two records.

| Language | PDF · 30 pages | Dinter · 3 interactive views |
|---|---|---|
| English | [Download PDF](Examples/marea/en/Marea-Norte.en.pdf?raw=1) · 62,376 bytes | [Download Dinter](Examples/marea/en/Marea-Norte.en.dinter?raw=1) · 11,599 bytes |
| Spanish | [Download PDF](Examples/marea/es/Marea-Norte.es.pdf?raw=1) · 62,956 bytes | [Download Dinter](Examples/marea/es/Marea-Norte.es.dinter?raw=1) · 11,719 bytes |

Both versions use the same [synthetic data generator](Examples/marea/generate.py). These are measured file sizes for this example. Viewer memory has not been measured.

![The three Dinter views and the coverage filtered by family and status](docs/screenshots/marea-filter-en.png)

## Create a document with AI or software

The authoring workflow uses a **manifest and local assets**. The schema describes what controls display and how they connect to the data. A dedicated editor is unnecessary for this workflow. An AI assistant, script or reporting system can generate the same inputs. The published file opens in read-only mode, with filter changes confined to the reading session.

Attach the [schema](Spec/manifest.schema.json) and [sample manifest](Examples/ladera-en/manifest.json) to your assistant and try this prompt:

> Generate a Dinter v1 manifest for a monthly operations report. Include an overview, an exploration view and a methodology view. Connect a status dropdown to the table and add a metric that sums the visible numeric values. Put the cover illustration in the recursos folder. Return the manifest and assets or, if you can run the CLI, return a validated .dinter. Use the supplied schema and state which checks you ran.

With the .NET SDK installed, package and validate the sample from a checkout:

~~~sh
dotnet run --project Tool -- pack Examples/ladera-en/manifest.json ./Ladera-Solar.en.dinter
dotnet run --project Tool -- validate ./Ladera-Solar.en.dinter
dotnet run --project Tool -- inspect ./Ladera-Solar.en.dinter --json
~~~

On Windows, **Open HTML** imports supported HTML into native controls and lets you save a .dinter file. Custom JavaScript and unsupported HTML behaviour need to be expressed using Dinter's controls.

## Does the extension need to be registered?

People can create or read .dinter files without registering an account or registering the extension. The operating system associates the extension with a viewer when it is installed or selected. A public MIME registration is a separate step for wider interoperability. Dinter uses **application/vnd.dinter.document** as its media-type identifier. [IANA media type registration](https://www.iana.org/form/media-types)

## Project and licences

- [Build and contribute](CONTRIBUTING.md) · [Report a security issue](SECURITY.md)
- [MPL 2.0](LICENSE) covers the project code, including the machine-readable schema.
- [CC BY 4.0](Spec/LICENSE.md) covers the format documentation.
- The [brand policy](TRADEMARKS.md) covers the name, logo and official releases.
