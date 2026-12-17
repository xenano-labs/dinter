# Working with a Dinter file

Use the paths relative to this guide. Work in a writable folder outside the skill. Keep the author's originals intact.

**Creating.** [start.json](start.json) shows the required envelope. Copy its format and version fields. Replace the content freely. Look up only the fields you need in the [schema](../Spec/manifest.schema.json). The [format reference](../Spec/FORMAT.en.md) explains constraints that span several fields. An [example with linked values](../Examples/v3/Decision-en.json) is available if you need to trace a binding.

**Media.** Put the files you use beside the manifest under `recursos/` and refer to them by relative path. For embedded media use PNG or JPEG with descriptive text, PCM WAV with a title and transcript or sound description, or MP4 with a title. Use only material you can account for. Audio starts muted. Keep essential information available in silence.

**Reading or revising.** Inspect the package with the bundled Python SDK. From `../Sdk/python/`, run `python -m dinter_sdk.cli inspect /path/to/original.dint`. For editing, `read_package` returns the manifest and original resource bytes. Preserve resource paths and identifiers referenced elsewhere.

**Delivery.** Use Python 3.10+ with Brotli and jsonschema. Run the supplied packer with fresh output paths.

```sh
python deliver.py /path/to/manifest.json /path/to/Document.dint
```

The packer reopens the file, checks the manifest and resource bytes and produces a ZIP containing just the document. Resolve errors and run again. Check the actual content and intended behaviour separately. Use the reader or its engine when available. Report what you could verify. Never claim to have delivered an internal path or a manifest as an attachment.
