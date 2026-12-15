# Releasing the Dinter SDK

The SDK has its own version. Keep the NuGet project, the npm package, the Python project, the sample consumer and the install examples in sync. The app preview links describe the files already shipped with that app tag.

## Verify the candidate

Use a successful reviewed build of the exact commit. Download the `dinter-sdk` artifact from GitHub Actions. It contains the original distributions and the SDK bundle. Use an empty directory for each candidate. Compare the artifact's commit with the approved revision before proceeding.

From the extracted artifact directory, verify the checksums and distribution metadata with the following commands. The npm command is a local publication rehearsal.

```sh
sha256sum --check SHA256SUMS.txt
python -m twine check --strict dinter_sdk-0.3.0-py3-none-any.whl dinter_sdk-0.3.0.tar.gz
npm publish --dry-run --ignore-scripts --access public ./xenano-labs-dinter-sdk-0.3.0.tgz
```

The CI job installs the NuGet package from an isolated local feed and exercises the three SDKs. To reproduce the NuGet check from the repository root, build the CLI and run the consumer against an extracted SDK bundle.

```sh
dotnet build Tool -c Release
python Tests/SdkConsumer/check.py artifacts/unpacked artifacts/unpacked/ejemplos
python Tests/SdkConsumer/skills.py artifacts/unpacked/Skills
```

## Publish approved files

Confirm package ownership and version availability with the maintainers of each registry. Use an authorised publishing account or scoped credential for each service. Keep tokens out of the repository and logs. These commands publish publicly. Run only the commands for registries approved by the release owner.

```sh
dotnet nuget push Dinter.Sdk.0.3.0.nupkg --source https://api.nuget.org/v3/index.json --api-key "$NUGET_API_KEY"
npm publish --ignore-scripts --access public ./xenano-labs-dinter-sdk-0.3.0.tgz
python -m twine upload dinter_sdk-0.3.0-py3-none-any.whl dinter_sdk-0.3.0.tar.gz
```

Record the successful uploads separately. If one fails, verify what is already public before resuming. Install each published version in a fresh consumer and repeat the examples in the SDK guide. Only then link the public registry pages from both languages. For the next app release, point the project and SDK guides and `llms.txt` at that tag's SDK ZIP and run `python scripts/release-assets.py output output/release --check-links`.
