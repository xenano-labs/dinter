<p align="center"><img src="Viewer/Assets/Dinter.png" width="72" alt="Dinter"></p>

# Dinter

**Open, interactive documents you can use offline.** &nbsp; [Leer en español](README.es.md)

Dinter is a file format and a native viewer for reports, catalogues and guides that people need to explore. A single .dinter file can bring together an illustrated cover, searchable data, filters, comparisons and collapsible sections. Share the file and let people explore it on their device. Reading local content requires no account, subscription or cloud service.

[Download a viewer](https://github.com/xenano-labs/dinter/releases) · [Download the sample document](Examples/ladera/Ladera-Solar.dinter?raw=1) · [Format specification](Spec/FORMAT.en.md)

![Dinter on Windows showing Ladera Solar, with a branded header and an illustration of a solar plant](docs/screenshots/desktop-cover.png)

## Try it in two minutes

1. Install the viewer from the table below and download [Ladera Solar.dinter](Examples/ladera/Ladera-Solar.dinter?raw=1), a report about six fictional solar plant sectors.
2. Open it in Dinter, go to **Producción** and select **En revisión** under **Estado**. The report changes from **776 MWh across 6 sectors** to **223 MWh across 2 sectors**.
3. Sort by production, select both rows and choose **Comparar**. Open **Criterios** to see how the total is calculated. You can try these steps offline.

![The filtered report shows 223 MWh, two matching sectors and comparison controls](docs/screenshots/desktop-filter.png)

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
| Windows x64 | Run **Instalar-Dinter-2.0.exe**. Double-click a .dinter file or use **Abrir documento**. | Both document modes were exercised in automated Windows viewer tests. |
| Android | Open the APK on a 64-bit device running Android 8 or later. If Android asks, allow installs from the app that opened the APK. In Dinter, choose **Abrir documento**. | Tested on Android 16 in airplane mode. A user also confirmed the APK worked on their device. |
| Linux | On Debian or Ubuntu, use your package installer to install the .deb for amd64 or arm64. From a terminal, use **sudo apt install ./Dinter-Linux-amd64.deb**, replacing the filename if you use ARM64. | The x64 package was run and its filter was tested on Ubuntu. The ARM64 package was structurally checked. |
| macOS | Download the ZIP for Apple Silicon or Intel, extract it, and move **Dinter.app** to **Applications**. | Cross-built preview bundles. Launch on macOS and Apple notarisation are pending. |
| iOS and iPadOS | The [iOS project](iOS/README.md) is available for building on a Mac. | The managed code builds. A signed installer and device tests are pending. |

If your device has no file association yet, start Dinter and use **Abrir documento**. The screenshots use the Spanish sample and viewer controls. Links and remotely hosted media depend on the device's network connection.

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

**Page count, disk size and memory use are separate measures.** Ladera Solar holds three views, six data rows and one embedded illustration in **10,799 bytes**. That is the size of this particular file. A text-heavy PDF may be smaller than a Dinter document with substantial imagery. Compare equivalent information and media quality, measuring file size and viewer memory use separately.

## Create a document with AI or software

The authoring workflow uses a **manifest and local assets**. The schema describes what controls display and how they connect to the data. A dedicated editor is unnecessary for this workflow. An AI assistant, script or reporting system can generate the same inputs. The published file opens in read-only mode, with filter changes confined to the reading session.

Attach the [schema](Spec/manifest.schema.json) and [sample manifest](Examples/ladera/manifest.json) to your assistant and try this prompt:

> Generate a Dinter v1 manifest for a monthly operations report. Include an overview, an exploration view and a methodology view. Connect a status dropdown to the table and add a metric that sums the visible numeric values. Put the cover illustration in the recursos folder. Return the manifest and assets or, if you can run the CLI, return a validated .dinter. Use the supplied schema and state which checks you ran.

With the .NET SDK installed, package and validate the sample from a checkout:

~~~sh
dotnet run --project Tool -- pack Examples/ladera/manifest.json ./Ladera-Solar.dinter
dotnet run --project Tool -- validate ./Ladera-Solar.dinter
dotnet run --project Tool -- inspect ./Ladera-Solar.dinter --json
~~~

On Windows, **Abrir HTML** imports supported HTML into native controls and lets you save a .dinter file. Custom JavaScript and unsupported HTML behaviour need to be expressed using Dinter's controls.

## Does the extension need to be registered?

People can create or read .dinter files without registering an account or registering the extension. The operating system associates the extension with a viewer when it is installed or selected. A public MIME registration is a separate step for wider interoperability. Dinter uses **application/vnd.dinter.document** as its media-type identifier. [IANA media type registration](https://www.iana.org/form/media-types)

## Project and licences

- [Build and contribute](CONTRIBUTING.md) · [Report a security issue](SECURITY.md)
- [MPL 2.0](LICENSE) covers the project code, including the machine-readable schema.
- [CC BY 4.0](Spec/LICENSE.md) covers the format documentation.
- The [brand policy](TRADEMARKS.md) covers the name, logo and official releases.
