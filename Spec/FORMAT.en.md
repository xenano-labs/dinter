# Dinter format overview

The reader dispatches by the structure of the package, using the manifest at its root. The [.dint v1 JSON Schema](manifest.schema.json) and the [full project specification in Spanish](ESPECIFICACION.md) document the authoring contract. The tests and [synthetic example](../Examples/ladera/manifest.json) show the expected behaviour.

## Binary container

A `.dint` uses its own container with a signature and independently compressed Brotli streams (RFC 7932). The same container carries both document models. All integers are little-endian. The container revision and the document model version are independent.

| Byte offset | Size | Value |
|---|---:|---|
| 0 | 8 | Signature `44 49 4E 54 0D 0A 1A 0A` |
| 8 | 1 | Container revision `1` |
| 9 | 8 | Absolute byte offset of the compressed directory |
| 17 | 4 | Decompressed size of the directory in bytes |
| 21 | Variable | Consecutive Brotli resource streams in directory order |
| Directory offset | To end of file | One Brotli stream containing the directory |

The decoded directory starts with a four-byte entry count. Each record then contains a two-byte UTF-8 name length, the name bytes, a four-byte decoded size and a four-byte compressed size. The name is strict UTF-8 without a terminator. Names are unique and case-sensitive. Each Brotli stream must consume exactly its declared compressed bytes and produce exactly its declared decoded size. The resource streams must end at the directory offset. The decoded directory has no trailing bytes.

The container limits are 256 MiB on disk, 8 MiB for the decoded directory, 1 to 65,535 entries, and 1 to 65,535 bytes per name. A compressed stream may exceed its decoded size by at most 65,536 bytes. Each model imposes further limits and only accepts its declared entries. Readers must reject unknown revisions, duplicate names and inconsistent lengths. Treat entry names as logical identifiers and validate them against the document model before accessing any resources.

Use the current CLI to migrate an existing publication with `dinter repack source.dint destination.dint`. Opening and migrating existing packages are separate from authoring a new file, which always uses the binary container. No password is required. This is a documented format and provides no confidentiality guarantee.

## Interactive package (version 1)

An interactive Dint contains **manifest.json** and the local resources referenced by that manifest. Use UTF-8 for the manifest. The **format** value is **interactive-document** and **version** is **1**. Resources use relative paths under **recursos/**. The reader validates the expected files and checks resource and archive sizes before use.

PNG and JPEG resources have a maximum dimension of 16,000 pixels per side and a maximum area of 48 million pixels. External links use HTTP or HTTPS without embedded credentials.

A manifest declares pages, blocks and optional datasets. A selector chooses a value, a table can filter by that value, and a metric evaluates matching rows in the reader session. Include a stable ID for any page or block referenced by another component. The package stores the document and its assets. Filter selections and comparisons are session state.

### Embedded audio

An audio block uses a title, a transcript in text and a resource under recursos/. The resource is a standard PCM WAV with a 44-byte header, 16-bit samples, one or two channels, and a sample rate from 8 to 48 kHz. The recording is included in the .dint and plays offline with a compatible reader. Audio starts when the reader requests playback.

### Video

Use a `link` block for a YouTube share URL. Readers with the official player open it on demand, and other readers can still follow the link. An MP4 `video` block uses a direct HTTPS URL without credentials. Only include `offlineBytes` when you have permission to distribute the MP4. Supply its exact size in bytes, up to 128 MiB. The reader shows the size before saving a local copy. Readers that do not recognise `offlineBytes` require a manifest without that field.

## Input fields

An `input` block requires `id`, `title` and `inputKind`. Use `text`, `multiline`, `number`, `date`, `time`, `email`, `tel`, `url`, `color`, `checkbox`, `switch` or `range`. Use `selector` for a list of predefined options. The reader uses text controls for date, time and colour entry. Android supplies the appropriate keyboard where available.

- Set `placeholder` for a hint, `text` for persistent help and `clearable: true` to add a clear action to a text-entry control. Use `initial` for an initial string value. Use `"true"` or `"false"` for a checkbox or switch and a decimal string with a dot for numbers. Add `minimum` and `maximum` to a range. A range defaults to its minimum and a checkbox or switch defaults to false.
- Apply `style` with `foreground`, `background`, `borderColor`, `borderWidth`, `radius`, `padding` and `margin`. Use `resource` for an optional PNG or JPEG icon under `recursos/`.
- A table filter can reference the input ID using `filters[].selector`. Match a numeric, boolean or text input to the corresponding dataset field type. The filter uses exact equality and ignores an empty text or number entry. Readers keep values in the session while navigating and leave the published .dint file read-only.

These blocks require a viewer that supports `input`. [English example](../Examples/inputs/manifest.en.json) · [Spanish example](../Examples/inputs/manifest.es.json)

## Fixed-page package (version 2)

The manifest contains the same **format** value, **version: 2** and **mode: fixed-layout**. Each page refers to its PNG at **paginas/NNN.png**, declares its pixel dimensions and contains searchable rows. Each row has text and a box of four normalised coordinates **[left, top, right, bottom]**. The index points to one-based page numbers and can identify the source and target boxes for in-document navigation. **sourceSha256** records the source fingerprint generated by the packer. It is not a digital signature.

The [reader model](../Faithful/FixedPackage.cs) and the [packer](../Faithful/pack_fixed.py) are reference implementations. The fixed-page reader highlights search results using the indexed boxes. The Python packer requires the `PyMuPDF` and `Brotli` packages.

Fixed-page archives contain exactly one manifest and the declared page images. The reader checks the actual PNG dimensions against the manifest before decoding a page. Archive limits are 256 MiB compressed and 512 MiB for all entries before compression.

## File associations and provenance

New documents use **.dint**. The reference reader can also open previously produced packages for compatibility. The project media-type identifier is **application/vnd.dinter.document**. The media type and file extension help choose a reader. Readers should validate the manifest and package contents. The signature identifies the file format. Authenticity requires a separate verification mechanism.

[Documentation licence](LICENSE.md)
