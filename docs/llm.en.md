[Leer en español](llm.es.md)

# Create and read Dinter documents with an LLM

## Author in the Dinter editor

1. Open **Editor** and set up **AI provider** if you have no connected model. On Android this option is under **⋮**. Once connected, open **Authoring assistant** on desktop or **AI** on Android.
2. Ask for the document in plain language. You can write “Make a .dint to present these figures” and paste the text or data into the message. Attach images, documents or other material if you have them. The assistant proposes a structure and controls suited to the content and purpose. Select **Send**.
3. Select **Preview proposal** before applying it to your draft. You can keep editing while the assistant responds. If the draft has changed since you sent the request, ask for a new proposal to keep your edits. Select **Save .dint** to validate and package the result.

### Preserve, adapt or create

Tell your agent which passages to preserve, what to reorganise and where to invent. In Dinter 3.1, start the request with `/preserve` to protect text attachments. An unmarked file protects all its text. Inside a script, wrap each protected passage in `[[literal]]` and `[[/literal]]`. Surrounding stage directions remain available as context. For a message without text attachments, put the request on the first line and the original on the following lines.

> /preserve Follow my script. Use the photo at the entrance and place the video next to the assembly instructions.

The editor asks for ordered references and inserts the original text locally into the proposal. Only references in text blocks are checked and replaced. Place each reference in a text block of its own. Missing, repeated or out-of-order references there cause rejection. The provider still receives the text. Protection covers passages as extracted for this request. Check layout, OCR and new contributions separately. For long sources, prepare separate parts in fresh documents and combine the reviewed material manually. A further /preserve request requires a draft without live interactions whose serialized size is at most half the context limit. Subsequent edits remain possible.

The speaker appears only if the current page offers a sound cue. Use “note” on a text span for optional context and “soundAt” on a sound binding to wait for a passage. Visited pages persist between sessions if you choose to remember answers. [Creative direction skill](../Skills/dinter-direccion-creativa.zip?raw=1)

### Optional shortcuts

With a connected provider, use `/infographic` for a visual summary, `/mindmap` for an expandable topic map or `/interactive` for a simulation. You can also describe the result in your own words.

[Download skills for external agents](../Skills/README.md)

### Providers

In **AI provider**, choose a service and select **Refresh models**. Choose a model or leave **Automatic** to select the first compatible catalogue entry. **Connect** checks the catalogue without generating content. Some catalogues are public. Only the first authoring request confirms access to a model.

| Connection | What to provide |
|---|---|
| Ollama | Local server address, usually `http://127.0.0.1:11434` |
| OpenAI, Anthropic, Google Gemini | Your provider’s API key |
| OpenRouter, DeepSeek, Mistral AI, Kimi, Groq, xAI, OpenCode Console | The selected service’s API key. OpenCode Console uses the OpenCode inference catalogue |
| [Qwen](https://www.alibabacloud.com/help/en/model-studio/compatibility-of-openai-with-dashscope) | Model Studio key and HTTPS base URL for your workspace and region ending in `/compatible-mode/v1` |
| [LM Studio](https://lmstudio.ai/docs/developer/openai-compat) | Start the server at `http://127.0.0.1:1234/v1`. Supply a key if required |
| Compatible · Chat Completions or Responses | A trusted base URL such as `https://server.example/v1` and a key if required. To test Ollama on this device use `http://127.0.0.1:11434/v1` |

Dinter 3.1.3 includes Ollama, OpenAI, Anthropic and Google Gemini. The other options require a build with the new profiles.

Compatible APIs must provide `GET models` and either `POST chat/completions` or `POST responses` under the base path. Omit those operations, credentials and query parameters from the URL. Use HTTPS except on the same device. On a phone, `127.0.0.1` means the phone itself. Use trusted servers and check the destination before sharing material.

Dinter remembers fixed service keys in Windows Credential Manager, Apple Keychain, Android Keystore-protected storage or Linux Secret Service. Leave the key blank to reuse it or choose **Forget key** to remove it. LM Studio, Qwen and custom connections last for this session only. Entering a custom address never reuses stored keys.

Compatible profiles display context and output limits when advertised. Dinter offers image sharing only when it detects support. It requests JSON mode when advertised and validates proposals before applying them. Try another model if the response is truncated or incomplete.

On Linux, macOS, Android, iOS and iPadOS, you can also point Dinter at a trusted HTTPS Ollama server on another machine. The catalogue shows models installed on that server.

- **Attach files** accepts PCM WAV audio and MP4 video as document assets. Dinter shares their names and resource references with the provider and keeps the files for local packaging. It also reads text locally from PDF, Word (.docx), Excel (.xlsx and .xls), PowerPoint (.pptx), HTML, TXT, Markdown, CSV, TSV, JSON, XML, YAML and logs. Apply OCR first to scanned PDFs. Save older Word (.doc) files as .docx or PDF.
- **Attach images** adds local PNG and JPEG files. Insert them into the `.dint` for offline use, or select **Send attached images to the model** if you want a model with vision to analyse them. Where the operating system supports file drag and drop, you can drop documents and images together into the chat.

When you select **Send**, Dinter passes your request, the built-in skill, the schema and document context, including extracted attachment text, to the selected provider.

### Reuse existing HTML

If you already have content in HTML, open it in the editor and select **Send** to use the prefilled conversion request. Links to supported headings and sections become links to Dinter pages. If the response drops pages, internal or external link destinations, or resources, the editor keeps the imported draft. You can save it or request a more specific change. [Download the Spanish HTML sample](../Examples/authoring/guia.html?raw=1)

## Create a .dint with an external assistant

You can start with the content in your message. Add images, video, audio or documents when they belong in the material. Indicate the purpose when it matters and let the skill guide the assistant's presentation choices. The assistant needs to access any material it uses, generate a binary file and return it to you.

> Make a .dint to present this quarter's production. North: 120 MWh, operating. South: 90 MWh, under review. East: 70 MWh, operating. Use the attached photo of the site.

Share the specification, v1, v2 and v3 schema or an example when the assistant needs format instructions. The dinter-documents skill covers styling, packaging and validation. Enable it in an assistant that supports skills or attach the `SKILL.md` file as instructions. [Specification](../Spec/FORMAT.en.md) · [Schema](../Spec/manifest.schema.json) · [Examples](../Examples/README.md) · [Dinter documents skill](../.agents/skills/dinter-documents/SKILL.md)

### What `manifest.json` does

It is the structured description the viewer reads from inside the document. It describes the pages, data, filters, calculations and references to assets such as images. The assistant generates it from your request and source files, packages it with the assets, and returns a single `.dint` file. Your inputs are the request and the source files.

The assistant can use any packer that implements the specification, including its own implementation. The Dinter CLI is one option. If your assistant can only return text or cannot attach binary files, use an assistant that can deliver the finished `.dint`.

## Create an interactive document from a PDF

Attach the PDF and ask “Convert this report to a .dint.” If you have a specific audience or purpose, include it. The skill guides the assistant's reading structure, preservation of material conditions and references, and verification of values. For a scanned PDF, use an assistant that can recognise its text.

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

> The attachment is an interactive Dinter v1 document. If you have a compatible reader, use the document content directly. You can also analyse JSON extracted from the document. Use the manifest data to explain the views, identify the available filters and calculate the total for rows that match the requested status. Distinguish the document values from your calculations and tell me if you need an image that is missing from the JSON.

If the assistant only accepts text, you can attach **Report.json** extracted with any compatible tool. The Dinter CLI is one option.

~~~sh
dotnet run --project Tool -- inspect ./Report.dint --json > Report.json
~~~

This output includes data, blocks, their relationships and the asset inventory. You can attach relevant images separately.

## Authoring for integrations

To automate authoring in C#, Node.js or Python, see the [SDK examples](../Sdk/README.md). The schema defines v1, v2 and v3 manifests and the specification explains how to package resources. To use the Dinter CLI, install the .NET SDK and run these commands from the repository root. Choose a fresh output filename and validate the file after packaging. [Schema](../Spec/manifest.schema.json) · [Specification](../Spec/FORMAT.en.md)

~~~sh
dotnet run --project Tool -- pack ./manifest.json ./Report.dint
dotnet run --project Tool -- validate ./Report.dint
~~~

## Registration and recognition

- **File extension.** You can create and share .dint files without registering the extension or creating an account. The operating system associates the file with a viewer when it is installed or selected.
- **Media type.** The project uses **application/vnd.dinter.document** as its identifier. It is not currently listed in the [IANA application media type registry](https://www.iana.org/assignments/media-types/application.csv). Formal IANA registration is a separate step that can improve Internet interoperability. [IANA media type registration](https://www.iana.org/form/media-types)
- **LLM support.** There is no universal registry that teaches a new format to assistants. Each application decides which attachments it accepts and which tools it can run. Share the schema and sample with the assistant or integrate the Dinter operations in the application you use.
