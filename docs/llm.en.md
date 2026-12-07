[Leer en español](llm.es.md)

# Create and read Dinter documents with an LLM

Dinter is designed so an assistant or program can **generate a document directly from data**. That is why the authoring workflow uses a JSON manifest and local assets, with no dedicated editor. The schema defines views and controls. The packer validates and creates the file. The viewer reads the published file and runs its native controls offline.

## Give the assistant what it needs

To create a document, attach the [v1 JSON Schema](../Spec/manifest.schema.json), a [sample manifest](../Examples/ladera-en/manifest.json), and your report data and images. If the assistant can fetch URLs, share the [integration index](../llms.txt). If it can run commands, give it access to the Dinter packer. The extension and the index help identify the format. The assistant still needs access to the file or a representation it can read.

For an integration, expose these three operations. The CLI accepts command names in both English and Spanish.

| Operation | Input | Output |
|---|---|---|
| **pack / empaquetar** | JSON manifest and accompanying local assets | A .dint file |
| **validate / validar** | A .dint file | Validation result |
| **inspect --json / inspeccionar --json** | An interactive v1 .dint file | JSON containing the manifest and resource inventory |

## Ask it to create a .dint

> Create a Dinter v1 interactive document using the attached data, schema and sample manifest. Organise it into Cover, Production and Methodology. Add a status filter, a sortable table and a total that recalculates for the visible rows. Preserve the source numbers and units. If you can run the CLI, package and validate the result and attach Report.dint. If your environment only supports text, return the JSON manifest and list the local assets it needs.

If the assistant returns **manifest.json** and assets, put them in the same folder using their declared paths, such as **recursos/cover.png**. Choose a new output filename. From a repository checkout with the .NET SDK installed, run the following in Bash or PowerShell 7+.

~~~sh
dotnet run --project Tool -- pack ./manifest.json ./Report.dint && dotnet run --project Tool -- validate ./Report.dint
~~~

The `&&` runs validation only after packaging succeeds. In Windows PowerShell 5.1, run the commands separately and validate only after the packer reports that it created the file. The packer needs valid JSON and the referenced resources. Renaming a text response or an HTML file does not create a valid package.

## Add images and video

> Use the attached PNG or JPEG as the cover illustration. Include a short description and package the image so it is available offline. In Methodology, add a video block with the direct HTTPS MP4 URL I supplied and a descriptive title. Keep the text and data usable offline.

Use an `image` block with a resource path relative to the manifest and a text description. The packer includes the referenced PNG or JPEG. For an MP4, use a `video` block with a title and a direct HTTPS URL without credentials. Use the YouTube Share URL in a `link` block for the official online player. To enable offline saving for an MP4 you have permission to distribute, specify its exact size in `offlineBytes` (maximum 128 MiB). Only include the field when the author supplied both permission and the byte count.

```json
[
  { "type": "image", "resource": "recursos/ladera.png", "text": "Illustration of the solar plant" },
  { "type": "video", "title": "A view of the solar plant", "url": "https://example.com/solar.mp4" },
  { "type": "link", "title": "Play the YouTube example", "url": "https://youtu.be/M7lc1UVf-VE" }
]
```

The `.dint` stores the video URL. With internet access, Windows and Android can play it inside the document. Direct MP4 files larger than 128 MiB may pass package validation, but the Windows viewer rejects them during playback. Linux, macOS and iOS offer an external link. When inspecting a document for an assistant, the JSON provides the resource inventory and video URL. Share the media themselves if the task requires analysing the image or video content. [Working example](../Examples/ladera-en/manifest.json)

## Create your own design skill

A skill is a folder with a text file called `SKILL.md`. Use it to describe the design you want the assistant to reproduce. Keep it with your team's project files and update it as your visual identity evolves.

1. Open the project folder where you prepare documents in Codex. Create `.agents/skills/my-dinter-design/` inside it and save a file named `SKILL.md` in that folder.
2. Copy the template and change the colours, corner radii and rules to suit your brand. Make sure `name` matches the folder name. If you use icons, give the agent their PNG or JPEG files.
3. Open a new chat in the same project and ask “Use `$dinter-documents` and `$my-dinter-design` to create a .dint report from these data.” For an assistant without skill discovery, attach the file and ask it to follow the instructions. Include the schema, an example and the assets. [Codex skill locations](https://developers.openai.com/codex/skills)

```markdown
---
name: my-dinter-design
description: Apply my team's visual identity when creating Dinter reports.
---

# Report design

- Use #17352E text on a #F5F6F1 background and #00634A for actions.
- Group fields by task. Use a 1 px #D5E0DB border, a radius of 14 and
  12 px padding. Place PNG icons next to short labels. Add supporting text
  and a clear action to fields that filter results.
- Leave space for longer labels on mobile.
- If an input filters a table, test one known result and then clear the field.
```

See the [format's input controls and style options](../Spec/FORMAT.en.md#input-fields) and the [complete sample manifest](../Examples/inputs/manifest.en.json). The official skill explains how to package and validate the result.

## Ask it to read a .dint

> The attachment is an interactive Dinter v1 document. If you can run the CLI, inspect it as JSON. Use the manifest data to explain the views, identify the available filters and calculate the total for rows that match the requested status. Distinguish the document values from your calculations and tell me if you need an image that is missing from the JSON.

If your platform rejects **.dint** attachments or the assistant has no file tools, export the textual representation and attach **Report.json**:

~~~sh
dotnet run --project Tool -- inspect ./Report.dint --json > Report.json
~~~

This output includes data, blocks, their relationships and the asset inventory. You can attach relevant images separately. This workflow covers the **interactive v1** format. For a version 2 fixed-page document, use the [specification](../Spec/FORMAT.en.md) and a reader that supports that mode.

## Registration and recognition

- **File extension.** You can create and share .dint files without registering the extension or creating an account. The operating system associates the file with a viewer when it is installed or selected.
- **Media type.** The project uses **application/vnd.dinter.document** as its identifier. It is not currently listed in the [IANA application media type registry](https://www.iana.org/assignments/media-types/application.csv). Formal IANA registration is a separate step that can improve Internet interoperability. [IANA media type registration](https://www.iana.org/form/media-types)
- **LLM support.** There is no universal registry that teaches a new format to assistants. Each application decides which attachments it accepts and which tools it can run. Share the schema and sample with the assistant or integrate the Dinter operations in the application you use.
