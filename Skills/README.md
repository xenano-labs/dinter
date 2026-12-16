# Create with Dinter skills

[Español](README.es.md) · [Back to Dinter](../README.md) · [SHA-256 checksums](https://github.com/xenano-labs/dinter/releases/download/v3.1.2/SHA256SUMS.txt)

A skill gives an authoring agent instructions and examples. Readers only need Dinter and the finished `.dint` file.

| Download | When to use it | Try asking |
|---|---|---|
| [dinter-documents.zip](https://github.com/xenano-labs/dinter/releases/download/v3.1.2/dinter-documents.zip) · [Instructions](../.agents/skills/dinter-documents/SKILL.md) | Create, review and read any kind of document. Includes the schema and reference manifests. | “Create a .dint from these two recipes. Adjust the shopping list to the number of guests.” |
| [dinter-relatos.zip](https://github.com/xenano-labs/dinter/releases/download/v3.1.2/dinter-relatos.zip) · [Instructions in Spanish](dinter-relatos/SKILL.md) | Create prose for continuous reading or a story with choices. Includes a Spanish railway mystery with its illustration and sound. | “Keep the story intact and let the reader discover the letters at their own pace.” |
| [dinter-direccion-creativa.zip](https://github.com/xenano-labs/dinter/releases/download/v3.1.2/dinter-direccion-creativa.zip) · [Instructions](dinter-direccion-creativa/SKILL.md) | Stage your own material with precise media placement and verbatim passages. Use an updated build for sounds and visited pages. | “Keep my labels intact. Reveal a recording in the first gallery after a visit to the second.” |

## Use a skill

1. Review the instructions. If your agent supports importing a skill ZIP, use the downloaded file. For folder-based agents, extract it and keep the folder containing `SKILL.md` and its references together. In a Codex project you can place it under `.agents/skills/` if it is not already present. This repository already includes the general skill there.
2. In a compatible agent, invoke `$dinter-direccion-creativa`, `$dinter-documents` or `$dinter-relatos` with your request. You can also supply the files as authoring instructions if your agent accepts attachments. Decide what material the agent can use and share.
3. Each download includes the Python SDK and `scripts/deliver.py`. Your agent needs Python 3.10 or later with Brotli and jsonschema, or another [SDK](../Sdk/README.md) or the [CLI](../Tool/Program.cs). Ask for a `.dint` attachment or, if the chat restricts extensions, a ZIP containing only the document. In Dinter 3.1.1, select that ZIP in **Open document**. For text-only chats, use Dinter’s assistant with a connected provider to create and save the file.

Dinter’s assistant already includes the general instructions. The downloads are for external agents. Dinter cannot import additional skills through the editor.

## Share a specialisation

Think of a lesson, a manual or a museum visit. Describe what the reader does, what changes and how to verify it. Choose a unique folder name such as `dinter-museums` and create a UTF-8 file named `SKILL.md`.

```markdown
---
name: dinter-museums
description: Create interactive exhibition tours as .dint documents.
---

Ask which works may be shown if that information is missing.
Offer two routes based on available time.
Describe each image and provide a way back to the contents.
Test both routes and verify that every image opens offline.
```

Test the skill in a fresh conversation with a brief request. Share the instructions, a sample you have permission to distribute and steps to verify it. Use relative paths and preserve licences. Keep credentials, private data and automatic downloads out of the package.

To propose a skill for this repository, follow the [contribution guide](../CONTRIBUTING.md). If you change a distributed skill, run `python Skills/build.py` from the root, followed by `python Skills/build.py --check` to verify the downloads and checksums.
