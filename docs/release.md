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

The CI matrix builds self-contained desktop packages. macOS packages are development artifacts. For a local build, publish the desired runtime and package it with Python. Packaging Mac bundles requires Pillow. Launch validation belongs on the target operating system.

La matriz de CI genera paquetes de escritorio con el runtime incluido. Los paquetes de macOS son artefactos de desarrollo. Para construir un paquete local, publica el runtime que corresponda y empaqueta con Python. El paquete de macOS requiere Pillow. Comprueba el arranque en el sistema de destino.

```sh
dotnet publish Desktop/Desktop.csproj -c Release -r linux-x64 --self-contained -o artifacts/publish/linux-x64
python Desktop/package.py amd64 artifacts/publish/linux-x64 artifacts/release/Dinter-Linux-amd64.deb

dotnet publish Desktop/Desktop.csproj -c Release -r osx-arm64 --self-contained -o artifacts/publish/osx-arm64
python Desktop/package.py mac artifacts/publish/osx-arm64 artifacts/release/Dinter-macOS-Apple-Silicon.zip
```

Use `linux-arm64` with target `arm64` for the ARM DEB, or `osx-x64` with target `mac` for Intel.

Usa `linux-arm64` con el destino `arm64` para el DEB ARM, u `osx-x64` con el destino `mac` para Intel.

## Mobile readers · Lectores móviles

Android publishes under its existing application ID. Use the existing beta signing identity to upgrade a beta installation. The Android preview uses a separate application ID. For iOS and iPadOS, see the [build and signing instructions](../iOS/README.md).

Android conserva su identificador de aplicación. Usa la identidad de firma de la beta existente para actualizar una instalación beta. La edición de prueba de Android usa un identificador separado. Para iOS y iPadOS, consulta [la compilación y firma](../iOS/README.md).

Tagged CI builds publish the Android beta APK when the repository has all four signing secrets for the existing key: `DINTER_ANDROID_KEYSTORE_BASE64`, `DINTER_ANDROID_KEY_ALIAS`, `DINTER_ANDROID_STORE_PASSWORD` and `DINTER_ANDROID_KEY_PASSWORD`. The build verifies the APK signature before attaching it.

Las compilaciones de etiquetas adjuntan el APK beta si el repositorio tiene configurados esos cuatro secretos para la clave existente. El workflow verifica la firma del APK antes de adjuntarlo.

The public Android Preview uses `app.dinter.preview` starting with 2.1.7. It can coexist with older Previews. Future Preview APKs must match the signing certificate in [`Android/preview-cert.sha256`](../Android/preview-cert.sha256). Tagged builds use `DINTER_ANDROID_PREVIEW_KEYSTORE_BASE64` and `DINTER_ANDROID_PREVIEW_STORE_PASSWORD` when configured. On Windows, [`Build-AndroidPreview.ps1`](../scripts/Build-AndroidPreview.ps1) can sign locally with the existing DPAPI recovery file and verifies that same certificate.

La Preview pública de Android usa `app.dinter.preview` desde la 2.1.7 y puede instalarse junto a las Preview anteriores. Los APK futuros deben coincidir con el certificado de firma de [`Android/preview-cert.sha256`](../Android/preview-cert.sha256). La compilación de etiquetas usa `DINTER_ANDROID_PREVIEW_KEYSTORE_BASE64` y `DINTER_ANDROID_PREVIEW_STORE_PASSWORD` cuando están configurados. En Windows, [`Build-AndroidPreview.ps1`](../scripts/Build-AndroidPreview.ps1) permite firmar localmente con el archivo de recuperación DPAPI existente y verifica ese mismo certificado.

## Release assets · Archivos de publicación

CI installs each Linux DEB and runs the editor from each unpacked macOS app. It verifies the provider selector and creates, edits, saves and reopens a sample document. CI also builds a Windows MSIX with a preview identity and an Android verification APK (`app.dinter.reader.verification`). The public Android Preview comes from the signing step for tagged releases or from the local signing script.

CI instala cada DEB de Linux y ejecuta el editor de cada aplicación de macOS tras extraerla. Comprueba el selector de proveedores y crea, edita, guarda y vuelve a abrir un documento de prueba. CI también construye un MSIX de Windows con identidad de prueba y un APK de verificación de Android (`app.dinter.reader.verification`). La Preview pública de Android se genera en el paso de firma de las publicaciones etiquetadas o mediante el script de firma local.

The iOS simulator runs only through the [manual development workflow](../.github/workflows/ios-development.yml), independently of pull requests and releases.

El simulador de iOS se ejecuta mediante el [workflow manual de desarrollo](../.github/workflows/ios-development.yml), de forma independiente de los pull requests y las publicaciones.

The [release workflow](../.github/workflows/release.yml) validates that the tag matches the product version and comes from `main`, runs CI and assembles a draft release with the Windows and Linux packages, signed Android Beta and Preview APKs when configured, bilingual examples and checksums.

El [workflow de publicación](../.github/workflows/release.yml) comprueba que la etiqueta corresponde a la versión del producto y sale de `main`, ejecuta CI y prepara un borrador de release con los paquetes de Windows y Linux, los APK Beta y Preview firmados de Android cuando están configurados, los ejemplos bilingües y las sumas de verificación.
