[Leer en español](CONTRIBUTING.es.md)

# Contributing to Dinter

Dinter is a personal project maintained in spare time. Responses, reviews and releases can take a while. The aim is to grow a community of people building better ways to create, read and share interactive documents. You can help with code, design, languages, accessibility, examples or testing.

## Make your first contribution

1. Check [open issues](https://github.com/xenano-labs/dinter/issues). For a large change, open an issue first with a concrete example so others can discuss the impact on the format and the readers.
2. Fork the repository, create a branch, and make one focused change. Use synthetic data for examples, screenshots and tests.
3. Build the projects you changed and run **dotnet run --project Tests/FormatChecks**. For a format change, include a compatibility example and update both language versions of the specification.
4. Open a pull request describing what someone can do differently and which platforms you tested. Reviews and automated checks may suggest changes. Everyone is welcome to ask for clarification or help.

## Collaboration and review

- Discuss changes respectfully and tie review comments to the behaviour, format or evidence. The maintainer may moderate personal attacks, harassment, spam and publication of private data.
- Contributors can work from forks. Write access is granted to specific maintainers for the work they own. Open a focused pull request and explain which platforms and cases you verified.
- The protected `main` branch requires a code owner to approve the latest changes and requires the configured checks and review conversations to pass or be resolved. The maintainer reviews any fixes proposed by people or bots before merging.
- Mention security-sensitive changes in the pull request. Include safe test evidence for parsers, file access, dependencies, permissions and publishing. Send vulnerability reports and sensitive details through the [private security channel](SECURITY.md).
- Use synthetic fixtures. Review the diff for secrets, signing material, private documents and personal data before pushing it. Report any inadvertent disclosure privately so it can be handled promptly.

## Keep the authoring skill current

Review [`$dinter-documents`](.agents/skills/dinter-documents/SKILL.md) before publishing a major release, or when a change materially affects the format, the controls available to authors, or the CLI workflow. Check its guidance against the documented format, the CLI and the examples, and update any instructions that have become outdated. Routine fixes and visual changes usually need no edit to the skill.

## Translations

User interface text lives in the .resx catalogues under **Core/Localization**. Add a catalogue named **Strings.<locale>.resx** and use the existing keys. The English catalogue provides the fallback for untranslated strings. When enabling the language on mobile, also update the platform's locale declaration. To preview a language on desktop, set the **DINTER_LANGUAGE** environment variable to its locale code before starting the viewer. Document text and example files are authored separately from the reader interface.

## Build locally

| Component | Command or entry point |
|---|---|
| Core, CLI and format checks | **dotnet run --project Tests/FormatChecks** |
| Windows editor, reader and HTML import | **dotnet build Unified/Unified.csproj -c Release** on Windows |
| Windows installer and portable ZIP | **./scripts/Build-Windows.ps1 -Verify** on Windows with PowerShell 7.3 or later (`pwsh`) |
| Linux and macOS viewer | **dotnet run --project Desktop** on a supported desktop |
| Android | Change to **Android**, run **dotnet workload restore**, then **dotnet build -c Release**, with the Android SDK and a compatible JDK installed. |
| iOS | Follow the [iOS instructions](iOS/README.md) on a Mac with a matching Xcode installation. |

The root and mobile SDK versions are in their **global.json** files. Run the mobile commands from their project folders. Never commit signing material or upload private reports as fixtures. See the [security policy](SECURITY.md) for private vulnerability reporting.
