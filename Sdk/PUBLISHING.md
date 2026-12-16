# Releasing the Dinter SDK

The SDK has its own version. Keep the NuGet project, the npm package, the Python project, the sample consumer and the install examples in sync. The app preview links describe the files already shipped with that app tag.

## Verify the candidate

Use a successful reviewed build of the exact commit. Download the `dinter-sdk` artifact from GitHub Actions. It contains the original distributions and the SDK bundle. Use an empty directory for each candidate. Compare the artifact's commit with the approved revision before proceeding.

Save the downloaded ZIP as `artifacts/dinter-sdk.zip`. Start at the repository root with fresh extraction directories. Run the following steps in a POSIX shell and stop if any check fails. The npm command is a local publication rehearsal.

```sh
python -m zipfile -e artifacts/dinter-sdk.zip artifacts/dinter-sdk
cd artifacts/dinter-sdk
sha256sum --check SHA256SUMS.txt
python -m twine check --strict dinter_sdk-0.4.2-py3-none-any.whl dinter_sdk-0.4.2.tar.gz
npm publish --dry-run --ignore-scripts --access public ./xenano-labs-dinter-sdk-0.4.2.tgz
```

The CI job installs the NuGet package from an isolated local feed and exercises the three SDKs. Return to the repository root, extract the inner SDK bundle and build the CLI. Run the consumer against the bundled examples and both galleries, then verify all three skills.

```sh
cd ../..
python -m zipfile -e artifacts/dinter-sdk/Dinter-SDK-0.4.2.zip artifacts/unpacked
dotnet build Tool -c Release
python Tests/SdkConsumer/check.py artifacts/unpacked artifacts/unpacked/ejemplos Examples/collection/*.dint Examples/insurance/*.dint
python Tests/SdkConsumer/skills.py artifacts/unpacked/Skills
```

## Publish approved files

Confirm package ownership and version availability with the maintainers of each registry. Use an authorised publishing account or scoped credential for each service. Keep tokens out of the repository and logs. These commands publish publicly. Run only the commands for registries approved by the release owner.

From the repository root, return to the verified distributions and check their hashes again before uploading.

```sh
cd artifacts/dinter-sdk
sha256sum --check SHA256SUMS.txt
```

```sh
dotnet nuget push Dinter.Sdk.0.4.2.nupkg --source https://api.nuget.org/v3/index.json --api-key "$NUGET_API_KEY"
npm publish --ignore-scripts --access public ./xenano-labs-dinter-sdk-0.4.2.tgz
python -m twine upload dinter_sdk-0.4.2-py3-none-any.whl dinter_sdk-0.4.2.tar.gz
```

Record the successful uploads separately. If one fails, verify what is already public before resuming. Install each published version in a fresh consumer and repeat the examples in the SDK guide. Only then link the public registry pages from both languages.

## Next app release

Keep the public download links unchanged. Run `python scripts/release-assets.py --check-links` to validate the next inventory. The build prepares updated guides inside the SDK packages. The [release workflow](../docs/release.md#publish-dinter--publicar-dinter) promotes the verified release to Latest after anonymous downloads. Permanent links in both languages follow that release. The app release includes the SDK ZIP and the individual NuGet, npm and Python files. Publication to external registries is a separate operation.
