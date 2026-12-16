# Create with Dinter skills

[Español](README.es.md) · [Back to Dinter](../README.md) · [SHA-256 checksums](https://github.com/xenano-labs/dinter/releases/latest/download/Dinter-SHA256.txt)

A skill gives an authoring agent instructions and examples. Readers only need Dinter and the finished `.dint` file.

| Download | When to use it | Try asking |
|---|---|---|
| [dinter-documents.zip](https://github.com/xenano-labs/dinter/releases/latest/download/dinter-documents.zip) · [Instructions](../.agents/skills/dinter-documents/SKILL.md) | Create, review and read any kind of document. Includes the schema and reference manifests. | “Create a .dint from these two recipes. Adjust the shopping list to the number of guests.” |
| [dinter-relatos.zip](https://github.com/xenano-labs/dinter/releases/latest/download/dinter-relatos.zip) · [Instructions in Spanish](dinter-relatos/SKILL.md) | Create prose for continuous reading or a story with choices. Includes a Spanish railway mystery with its illustration and sound. | “Keep the story intact and let the reader discover the letters at their own pace.” |
| [dinter-direccion-creativa.zip](https://github.com/xenano-labs/dinter/releases/latest/download/dinter-direccion-creativa.zip) · [Instructions](dinter-direccion-creativa/SKILL.md) | Stage your own material with precise media placement and verbatim passages. Use an updated build for sounds and visited pages. | “Keep my labels intact. Reveal a recording in the first gallery after a visit to the second.” |

## Installation

Download one ZIP above and extract its entire skill folder into the location for your agent. For the source version on this branch, use the ZIPs in this folder. Keep any customisations before replacing an existing skill. `~` means your home folder.

| Agent | Where to put the folder | Start a request |
|---|---|---|
| [Codex](https://developers.openai.com/codex/skills/) | Project `.agents/skills/` | Type `$dinter-documents` and your request |
| [OpenCode](https://opencode.ai/docs/skills/) | Project `.opencode/skills/` | Ask it to use the skill by name |
| [Claude Code](https://code.claude.com/docs/en/skills) | Project `.claude/skills/` | Type `/dinter-documents` and your request |
| [OpenClaw](https://docs.openclaw.ai/tools/skills) | Workspace `skills/` | Ask it to use the skill by name |
| [Hermes Agent](https://hermes-agent.nousresearch.com/docs/user-guide/features/skills) | `~/.hermes/skills/` | Ask it to use the skill by name |

For example, OpenCode should see `.opencode/skills/dinter-documents/SKILL.md` alongside `scripts/` and `references/`. Substitute `dinter-relatos` or `dinter-direccion-creativa` for `dinter-documents` as needed. Start a new conversation and check that the agent recognises the skill.

> Use dinter-documents. Turn my notes into a two-page lesson about the water cycle. Verify and attach the .dint. If the chat blocks the extension, attach a ZIP containing just that document.

The agent needs permission to read the materials, run a packer and write the result. Each ZIP includes the Python SDK and `scripts/deliver.py`. The agent environment needs Python 3.10 or later with Brotli and jsonschema. Another [SDK](../Sdk/README.md) or the [CLI](../Tool/Program.cs) also works. Decide which files the agent may share with the model. For text-only chats, use the assistant in Dinter with a connected provider.

Select the document or ZIP in **Open document**. Check the content, controls and media before sharing. [Test coverage and limitations](../Tests/AgentChecks/README.md#skill-compatibility).

Dinter’s assistant with a connected provider to create and save the file.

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
