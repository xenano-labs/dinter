# Build and verify Dinter · Compilar y verificar Dinter

The product version and mobile build number are defined in [Directory.Build.props](../Directory.Build.props). The document format has its own version. Dinter 2.1 reads interactive v1 documents and saves new files in the same format.

La versión del producto y el número de compilación móvil están en [Directory.Build.props](../Directory.Build.props). El formato tiene su propia versión. Dinter 2.1 abre documentos interactivos v1 y guarda los nuevos archivos con el mismo formato.

## Windows x64

Run the build in PowerShell 7.3 or later (`pwsh`).

Ejecuta la compilación en PowerShell 7.3 o posterior (`pwsh`).

```powershell
./scripts/Build-Windows.ps1 -Verify
```

Find the installer, portable ZIP and SHA-256 checksums in `artifacts/release/windows`. The verification opens a bundled sample, tests the offline reader and runs import, editing, preview and save with a simulated provider. It also checks the installer copy and file-association logic with an isolated Windows registry hive when available. `verification/resultado.txt` records the outcome.

El instalador, el ZIP portátil y sus SHA-256 quedan en `artifacts/release/windows`. La prueba abre un ejemplo incluido, comprueba el lector sin conexión y recorre la importación, edición, vista previa y guardado con un proveedor simulado. También verifica la copia de instalación y las asociaciones con una sección aislada del registro, cuando Windows permite crearla. El resultado queda en `verification/resultado.txt`.

For Microsoft Store, run the [MSIX workflow](../.github/workflows/store-msix.yml) on `main` with the Partner Center identity variables and a Store package version ending in `.0`. It builds an unsigned submission package.

Para Microsoft Store, ejecuta el [workflow de MSIX](../.github/workflows/store-msix.yml) desde `main` con las variables de identidad de Partner Center y una versión de paquete acabada en `.0`. El paquete para envío se genera sin firma.

## Linux and macOS · Linux y macOS

The CI matrix publishes self-contained readers. For a local build, publish the desired runtime and package it with Python. Packaging Mac bundles requires Pillow. Launch validation belongs on the target operating system.

La matriz de CI publica lectores con el runtime incluido. Para construir un paquete local, publica el runtime que corresponda y empaqueta con Python. El paquete de macOS requiere Pillow. Comprueba el arranque en el sistema de destino.

```sh
dotnet publish Desktop/Desktop.csproj -c Release -r linux-x64 --self-contained -o artifacts/publish/linux-x64
python Desktop/package.py amd64 artifacts/publish/linux-x64 artifacts/release/Dinter-Linux-amd64.deb

dotnet publish Desktop/Desktop.csproj -c Release -r osx-arm64 --self-contained -o artifacts/publish/osx-arm64
python Desktop/package.py mac artifacts/publish/osx-arm64 artifacts/release/Dinter-macOS-Apple-Silicon.zip
```

Use `linux-arm64` with target `arm64` for the ARM DEB, or `osx-x64` with target `mac` for Intel.

Usa `linux-arm64` con el destino `arm64` para el DEB ARM, u `osx-x64` con el destino `mac` para Intel.

## Mobile readers · Lectores móviles

Android publishes under its existing application ID. Use the existing beta signing identity to upgrade a beta installation. For iOS, see the [build and signing instructions](../iOS/README.md).

Android conserva su identificador de aplicación. Usa la identidad de firma de la beta existente para actualizar una instalación beta. Para iOS, consulta [la compilación y firma](../iOS/README.md).

Tagged CI builds publish the Android beta APK when the repository has all four signing secrets for the existing key: `DINTER_ANDROID_KEYSTORE_BASE64`, `DINTER_ANDROID_KEY_ALIAS`, `DINTER_ANDROID_STORE_PASSWORD` and `DINTER_ANDROID_KEY_PASSWORD`. The build verifies the APK signature before attaching it.

Las compilaciones de etiquetas adjuntan el APK beta si el repositorio tiene configurados esos cuatro secretos para la clave existente. El workflow verifica la firma del APK antes de adjuntarlo.

## Release assets · Archivos de publicación

CI also builds a Windows MSIX with a preview identity, an installable Android preview APK with its own application ID, and an iOS simulator app on pull requests. These verification artifacts are kept outside the public release. The Store and device distribution builds use their own identities and signing configuration.

CI también construye un MSIX de Windows con identidad de prueba, un APK de Android instalable con identificador propio y una aplicación de simulador iOS en los pull requests. Estos artefactos de verificación quedan fuera de la release pública. Las compilaciones para Microsoft Store y dispositivos usan sus propias identidades y configuración de firma.

The [release workflow](../.github/workflows/release.yml) validates that the tag matches the product version and comes from `main`, runs CI and assembles a draft release with the public assets and checksums. Verification output is available in CI separately.

El [workflow de publicación](../.github/workflows/release.yml) comprueba que la etiqueta corresponde a la versión del producto y sale de `main`, ejecuta CI y prepara un borrador de release con los archivos de distribución y sus sumas. Los informes de verificación quedan aparte en CI.
