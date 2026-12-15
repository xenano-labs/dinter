# Dinter format overview

The reader dispatches by the structure of the package, using the manifest at its root. See the [v1, v2 and v3 JSON Schema](manifest.schema.json), the [full specification in Spanish](ESPECIFICACION.md) and the [example catalogue](../Examples/README.md).

## Local fonts, text color and validation

A style's `fontFamily` is a local family name or an ordered comma-separated list such as `Georgia, serif`. The entire string is limited to 100 UTF-16 units. Each name must contain a non-space character. Permitted characters are BMP letters, decimal digits, ASCII spaces, hyphens and underscores. Use plain names without quotes, paths or URLs. A reader uses available local faces and platform substitutes. It never downloads fonts. The schema checks the list structure. SDKs and readers also check Unicode character categories and count UTF-16 units.

The page foreground applies to its heading and to paragraphs without a resolved text color. A nearer container foreground overrides the inherited color. Explicit text styles, live variants and the text theme take precedence over inheritance. Reader contrast preferences override document colors without rewriting the file.

The JSON Schema checks structure and operator arity. Validate the package with an SDK or the CLI as well. Cross-references, matching rich text, selection indices, numeric ranges, computed types, units, operation budgets and source PDF hashes depend on the document or its assets.

## V3 interaction extensions

Use Dinter 3.1 or later for these features. SDK 0.4.0 supports their declarations.

- A text span may have a local plain text `note` (1 to 2000 UTF-16 units with non-whitespace content), exclusive with `url` and `page`. Readers open it in place. Concatenate span text to reproduce the original block text.
- A binding with `sound` may use `soundAt` to reference a direct text block on the same page. Playback waits for the passage to reach the reading area. Anchored loops replace each other in document order. Missed one-shot cues do not queue up when sound is enabled. Timing depends on reading pace.
- The Boolean expression `["visited","archive"]` references an existing page ID. It starts false and becomes true on entry, before resolving blocks. Repeat visits are idempotent. Visits are session-local and persist only when remembering answers. Bookmarks omit visit history.
- In `live.bindings`, `sound` accepts `once` and `loop` on up to four direct child `audio` blocks per page. Each needs an ID, a local WAV resource and the usual transcript. Audio without `sound` retains manual playback.
- Sounds start muted. Once enabled, a cue starts on page entry or when its `when` condition becomes true. Without a condition it starts on entry or when sound is enabled. `once` plays once per activation and `loop` repeats. Hiding the block, leaving the page or muting the document stops playback. Redrawing the same state does not restart playback. Consent is never saved in the file.
- To test a reading path silently, run `dinter evaluate book.dint --visit=start --visit=archive --visit=start`. The `visible` field lists the IDs of visible top-level blocks on the last page. After `--`, every argument assigns a field, including `--visit=value` for a field named `--visit`.

## Version 3 live documents

Manifest version 3 uses the same binary container. Versions 1 and 2 reject `live`. Readers check the version before display. Export to v1 rejects live documents. Core checks expression semantics beyond the SDK structural schema.

The optional `live` object accepts the following keys.

- `rules` maps IDs to a formula containing `expr`, optional `unit` and optional `source`.
- `datasets` maps dataset IDs to a unique nonempty text column named by `key` and optional `columns`. Each computed column names a declared field absent from every source row.
- `bindings` maps block IDs to behavior. Linked plain text expands `{{ruleId}}` in titles and body. `when` refers to a Boolean rule and `progress` to a numeric rule. Set `export` to `text` to offer voluntary text export.
- A table binding accepts a Boolean expression `where` per row. A Boolean rule named by `differences` suppresses equal values in the comparison of selected visible rows. Chart `view` follows a table on the same dataset. `startField` supplies an interval start with the same unit as the end field.
- `variant` accepts hero, accent, card, warning and caption. Local style takes precedence. Text `artwork` is an array of up to 64 polygons with a hex `fill` and `points` containing 3 to 128 normalized coordinate pairs in the range 0 to 1.
- Run `dinter review file.dint` to print JSON warnings about unused references, source attribution and contrast. Warnings require editorial review. A failed package check returns an error.
- Run `dinter index-pdf source.dint indexed.dint` on a trusted authoring source to add `live.evidence` containing the PDF's hex SHA-256 and `pages`, an array of 1–512 inert page strings (65,536 characters per page, 1,000,000 total). A binding on text, a chart or progress can carry `"cite":{"page":1,"quote":"Example"}`. The quote must match the indexed text on that one-based page after whitespace normalization, with case retained, up to 2,000 characters. Page zero, absent quotes and digest mismatches fail validation. Check the extraction against the original before publication. The digest binds the referenced bytes but cannot prove faithful transcription. Readers display the supplied text offline. Image-only pages require a separate transcription.
- `sourcePdf` names an optional packaged PDF under recursos/. It is held for explicit extraction. Header and EOF checks cannot establish whether a PDF is safe. The reader never runs the file or opens it automatically.

An expression is a decimal, string, Boolean or an operation array beginning with an operator name. For example, `["round",["mul",["input","cost"],["percent",20]],2]` returns 20 percent rounded to two places. Ties round away from zero.

| Form | Meaning |
| --- | --- |
| `input id`, `rule id` | Control value or named rule. CLI selection indices start at zero. |
| `cell dataset key field`, `row field` | Original keyed value or row field. Filters can also use computed fields. |
| `aggregate operation table field` | sum, count, min, max or average of visible values. count with * counts rows. Other aggregations skip missing values. Filters and computed columns cannot depend on aggregates. |
| `add sub mul div min max round` | Binary arithmetic. round accepts 0 to 28 decimal places. abs and percent are unary. |
| `eq lt le gt ge and or not if` | Same-type comparison, logic and lazy conditional choice. |
| `date days concat` | Civil dates in YYYY-MM-DD or DD/MM/YYYY, first date minus second date in days and text concatenation. |
| `missing state` | unknown, excluded, unquoted or na. Missing values propagate and computed cells are omitted. Use a separate status column when the reason matters. |

Core rejects unresolved references, cycles and incompatible explicit units in sums or comparisons. Limits are 32 levels, 10,000 nodes and a static budget of one million operations. Arithmetic uses .NET decimal without currency conversion. Number inputs accept a decimal dot or comma without thousands separators.

For whole units, a `range` binding accepts a positive 32-bit integer `step`. Use integer endpoints between −10¹² and 10¹² with at most 10,000 intervals. Both the maximum and the initial value must be reachable from the minimum in whole steps.

A selector with a single null option can bind `optionsFrom` to a table ID. That table must use the selector in exactly one filter. Append up to 2,048 distinct non-null, nonblank source values in first-seen order. Computed columns cannot supply choices.

The last page, scroll offset, zoom and active tabs are associated with a fingerprint of the document and its resources. Remembering choices, dates, numbers, checkboxes and selected rows requires opt-in. Local JSON state has no additional encryption. Free text stays in the current session unless the reader separately enables protected note storage on Windows or Android. Field exports omit notes. JSON bookmarks contain only a version, fingerprint and page. Opening a document leaves the original intact.

Voluntary `dinter-answers` version 1 exports include a `fields` array. Entries have `id`, `label`, `kind`, `value` and an optional declared unit. The reader chooses valid answers or columns of visible selected rows on the current page. Zero-based `row` indices refer to the original row order. The preview shows the contents before saving. Text output includes resolved values and should also be reviewed before sharing.

Run `dinter evaluate Decision-en.dint n=40 days=3`. The two visible routes cost 90 and 110 euros.

## Binary container

A `.dint` uses its own container with a signature and independently compressed Brotli streams (RFC 7932). All integers are little-endian. The container revision and the document model version are independent.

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

The container does not provide confidentiality.

## Interactive package (version 1)

An interactive Dint contains **manifest.json** and the local resources referenced by that manifest. Use UTF-8 for the manifest. The **format** value is **interactive-document** and **version** is **1**. Resources use relative paths under **recursos/**. The reader validates the expected files and checks resource and archive sizes before use.

PNG and JPEG resources have a maximum dimension of 16,000 pixels per side and a maximum area of 48 million pixels. External links use HTTP or HTTPS without embedded credentials.

A manifest declares pages, blocks and optional datasets. A selector chooses a value, a table can filter by that value, and a metric evaluates matching rows in the reader session. Include a stable ID for any page or block referenced by another component. The package stores the document and its assets. Filter selections and comparisons are session state.

### Embedded audio

An audio block uses a title, a transcript in text and a resource under recursos/. The resource is a standard PCM WAV with a 44-byte header, 16-bit samples, one or two channels, and a sample rate from 8 to 48 kHz. The recording is included in the .dint and plays offline with a compatible reader. Audio starts when the reader requests playback.

### Video

Use a `link` block for a YouTube share URL. Readers with the official player open it on demand, and other readers can still follow the link. An external MP4 `video` block uses a direct HTTPS URL without credentials. Only include `offlineBytes` when you have permission to distribute the MP4. Supply its exact size in bytes, up to 128 MiB. The reader shows the size before saving a local copy.

With a reader that supports embedded MP4, a v2 `video` block can use a `resource` path under `recursos/` in place of `url`. The file travels in the document and plays offline. The normal package limits apply, including 24 MiB per media resource and 64 MiB total. An embedded video omits `offlineBytes` and cannot be exported to v1.

## Input fields

An `input` block requires `id`, `title` and `inputKind`. Use `text`, `multiline`, `number`, `date`, `time`, `email`, `tel`, `url`, `color`, `checkbox`, `switch` or `range`. Use `selector` for a list of predefined options. The reader uses text controls for date, time and colour entry. Android supplies the appropriate keyboard where available.

- Set `placeholder` for a hint, `text` for persistent help and `clearable: true` to add a clear action to a text-entry control. Use `initial` for an initial string value. Use `"true"` or `"false"` for a checkbox or switch and a decimal string with a dot for numbers. Add `minimum` and `maximum` to a range. A range defaults to its minimum and a checkbox or switch defaults to false.
- Apply `style` with `foreground`, `background`, `borderColor`, `borderWidth`, `radius`, `padding` and `margin`. Use `resource` for an optional PNG or JPEG icon under `recursos/`.
- A table filter can reference the input ID using `filters[].selector`. Match a numeric, boolean or text input to the corresponding dataset field type. The filter uses exact equality and ignores an empty text or number entry. Readers keep values in the session while navigating and leave the published .dint file read-only.

These blocks require a viewer that supports `input`. [English example](../Examples/inputs/manifest.en.json) · [Spanish example](../Examples/inputs/manifest.es.json)

## Native presentation in version 2

The manifest uses `format: "interactive-document"` and `version: 2`. V2 uses the same native container revision and resource rules. Dinter 2.2 accepts v1 and legacy `.dinter` directly. A document saved after a simple v1 edit keeps its manifest version. Applying a v2-only feature upgrades the saved document.

- `theme.page`, `theme.text` and `theme.group` supply default styles for pages, text and responsive groups. A local style overrides each corresponding property. The existing `style.layout` controls the column limit, minimum width, gap and order. The layout fits the available width and stacks as needed.
- Text blocks may be blank. If `spans` is present, concatenating the nonempty fragments must exactly reproduce `text`, including line breaks. A fragment supports bold, italic, code and highlight, plus one optional link. Use `page` for an existing page ID or `url` for an absolute HTTP(S) URL without credentials.
- A `chart` block requires a title, an existing `dataset` and a `chart` object. Set `category` to a text field ID and `value` to a numeric field ID. Values show the field's optional `unit`. Fields also support boolean data for tables and filters. An omitted or null numeric value appears as an em dash. A missing category uses the row number.
- Bar charts include zero in their common scale and display negative values to its left. `limit` defaults to 12 and accepts 1–60 rows. The reader reports remaining rows. `positiveColor` and `negativeColor` accept `#RRGGBB`. Charts use the dataset's source order and show an explicit empty state. A table filter on the same dataset affects that table and its metrics.

Run `dinter export-v1 source.dint compatible.dint` to produce a separate v1 package. The tool lists incompatible content by page and block and refuses the export if it contains a theme, chart, inline link or blank text block.

## File associations and provenance

The file extension is **.dint**. The project media-type identifier is **application/vnd.dinter.document**. The media type and file extension help choose a reader. Readers should validate the manifest and package contents. The signature identifies the file format. Authenticity requires a separate verification mechanism.

[Documentation licence](LICENSE.md)
