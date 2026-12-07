# Contributing to Dinter

Dinter files can contain interactive data or preserve a fixed page layout. Test both a new document and an existing fixture when editing the format reader. Use synthetic data for examples, screenshots and tests.

1. Fork the repository and create a topic branch.
2. Build the projects you changed and run the [format checks](Tests/FormatChecks/Program.cs).
3. Open a pull request with the visible change and the platforms you exercised. For a format change, include a compatibility example and update both language versions of the specification.

## Build locally

| Component | Command or entry point |
|---|---|
| Core, CLI and format checks | **dotnet run --project Tests/FormatChecks** from the repository root |
| Windows viewer | **dotnet build Unified/Unified.csproj -c Release** on Windows |
| Linux and macOS viewer | **dotnet run --project Desktop** on a supported desktop |
| Android | Change to **Android**, run **dotnet workload restore**, then **dotnet build -c Release**. The build needs the Android SDK and a compatible JDK. |
| iOS | Follow the [iOS instructions](iOS/README.md) on a Mac with a matching Xcode installation. |

The root and mobile SDK versions are in their **global.json** files. Run the mobile commands from their project folders. Never commit signing material or upload private reports as fixtures.
