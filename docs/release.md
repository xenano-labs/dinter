# Build and verify Dinter · Compilar y verificar Dinter

The product and mobile build numbers come from [Directory.Build.props](../Directory.Build.props). Dinter 3 opens v1, v2 and v3 documents. The format version is independent of the product version.

La versión del producto y el número de compilación móvil están en [Directory.Build.props](../Directory.Build.props). Dinter 3 abre formatos v1, v2 y v3. La versión del formato es independiente de la del producto.

## Windows x64

Run the build in PowerShell 7.3 or later (`pwsh`).

Ejecuta la compilación en PowerShell 7.3 o posterior (`pwsh`).

```powershell
./scripts/Build-Windows.ps1 -Verify
```

Find the installer, portable ZIP and SHA-256 checksums in `artifacts/release/windows`. The verification opens a bundled sample, tests the offline reader and runs import, editing, preview and save with a simulated provider. It also checks the installer copy and file-association logic with an isolated Windows registry hive when available. `verification/resultado.txt` records the outcome.

El instalador, el ZIP portátil y sus SHA-256 quedan en `artifacts/release/windows`. La prueba abre un ejemplo incluido, comprueba el lector sin conexión y recorre la importación, edición, vista previa y guardado con un proveedor simulado. También verifica la copia de instalación y las asociaciones con una sección aislada del registro, cuando Windows permite crearla. El resultado queda en `verification/resultado.txt`.

For a local Windows candidate, pass a prerelease version with `-CandidateVersion`. The app and both downloads show that version, and the script writes them to `artifacts/candidates/windows/<version>`.

Para un candidato local de Windows, indica una versión preliminar con `-CandidateVersion`. La aplicación y ambas descargas muestran esa versión. El script las guarda en `artifacts/candidates/windows/<versión>`.

The script runs the versioned installer executable in name-verification mode. Generate every catalogue package with `python scripts/build-examples.py` and add `-ExampleDirectory ./artifacts/examples` to open all of them during the Windows test.

El script comprueba el nombre ejecutando el instalador versionado en modo de verificación. Genera todo el catálogo con `python scripts/build-examples.py` y añade `-ExampleDirectory ./artifacts/examples` para abrir todos los paquetes del catálogo durante la prueba de Windows.

For Microsoft Store, run the [MSIX workflow](../.github/workflows/store-msix.yml) on `main` with the Partner Center identity variables and a Store package version ending in `.0`. It builds an unsigned submission package.

Para Microsoft Store, ejecuta el [workflow de MSIX](../.github/workflows/store-msix.yml) desde `main` con las variables de identidad de Partner Center y una versión de paquete acabada en `.0`. El paquete para envío se genera sin firma.

## Linux and macOS · Linux y macOS

CI builds self-contained Linux packages. macOS is in development and builds locally. Publish the desired runtime and package it with Python. Packaging Mac bundles requires Pillow. Check the app on the target operating system.

CI genera paquetes de Linux con el runtime incluido. macOS está en desarrollo y se compila localmente. Publica el runtime que corresponda y empaqueta con Python. El paquete de macOS requiere Pillow. Comprueba el arranque en el sistema de destino.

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

The public Android Preview uses `app.dinter.preview` starting with 2.1.7. It can coexist with older Previews. Tagged builds require `DINTER_ANDROID_PREVIEW_KEYSTORE_BASE64` and `DINTER_ANDROID_PREVIEW_STORE_PASSWORD`. CI checks the application ID, both version numbers and the pinned certificate. The Windows signing script uses the existing DPAPI recovery file and verifies the same certificate. [Certificate fingerprint](../Android/preview-cert.sha256) · [Local signing script](../scripts/Build-AndroidPreview.ps1)

La Preview pública de Android usa `app.dinter.preview` desde la 2.1.7 y puede instalarse junto a las Preview anteriores. La compilación de etiquetas exige `DINTER_ANDROID_PREVIEW_KEYSTORE_BASE64` y `DINTER_ANDROID_PREVIEW_STORE_PASSWORD`. Comprueba el identificador de aplicación, ambos números de versión y el certificado fijado. El script de Windows usa el archivo de recuperación DPAPI existente y verifica el mismo certificado. [Huella del certificado](../Android/preview-cert.sha256) · [Script de firma local](../scripts/Build-AndroidPreview.ps1)

## Release assets · Archivos de publicación

CI installs each Linux DEB, verifies the provider selector and creates, edits, saves and reopens a sample document. CI also builds a Windows MSIX with a preview identity and an Android verification APK (`app.dinter.reader.verification`). The public Android Preview comes from the signing step for tagged releases or from the local signing script.

CI instala cada DEB de Linux, comprueba el selector de proveedores y crea, edita, guarda y vuelve a abrir un documento de prueba. CI también construye un MSIX de Windows con identidad de prueba y un APK de verificación de Android (`app.dinter.reader.verification`). La Preview pública de Android se genera en el paso de firma de las publicaciones etiquetadas o mediante el script de firma local.

The iOS simulator runs only through the [manual development workflow](../.github/workflows/ios-development.yml), independently of pull requests and releases.

El simulador de iOS se ejecuta mediante el [workflow manual de desarrollo](../.github/workflows/ios-development.yml), de forma independiente de los pull requests y las publicaciones.

The release workflow verifies the tag and its ancestry on `main`. It assembles a draft with Windows and Linux packages, the required signed Android Preview, the optional signed Android Beta and the example catalogue. It derives filenames, download links, sizes and SHA-256 from the assembled files and checks GitHub's uploaded asset metadata. A maintainer can publish the draft after approval. [Release workflow](../.github/workflows/release.yml) · [Example catalogue](../Examples/README.md)

El workflow de publicación comprueba la etiqueta y su ascendencia en `main`. Prepara un borrador con los paquetes de Windows y Linux, la Preview de Android firmada obligatoria, la beta de Android firmada opcional y el catálogo de ejemplos. Genera nombres, enlaces, tamaños y SHA-256 a partir de los archivos del borrador y los coteja con GitHub. Un mantenedor puede publicar el borrador tras la aprobación. [Workflow de publicación](../.github/workflows/release.yml) · [Catálogo de ejemplos](../Examples/README.es.md)

## Una versión, un inventario de descargas

1. Actualiza `DinterVersion` y `DinterBuildNumber` en `Directory.Build.props`. Mantén alineadas las versiones de los tres proyectos del SDK. En `Examples/catalog.json` indica el lector mínimo real de cada ejemplo.
2. Ejecuta `python scripts/release-assets.py --sync-links` y revisa el resultado. Revisa también el texto de ambos README, el historial y las capturas según las funciones que recibe el usuario. Las versiones mínimas y los cambios históricos se conservan.
3. Ejecuta `python scripts/release-assets.py --check-links` y `python Skills/build.py --check`. El control de enlaces compara la documentación con el inventario de entrega. No acredita que los archivos sean públicos.
4. Tras integrar la revisión en main, etiqueta ese commit con la versión del producto. Verifica los activos del borrador y sus SHA-256. Después de publicar, descarga los archivos enlazados en ambos idiomas y compara sus bytes con `assets.json` y `SHA256SUMS.txt`.

## Candidatas y tiendas

La candidata se prepara desde una revisión concreta. El flujo de etiquetas crea un borrador preliminar y comprueba los archivos y sus huellas. El SDK se incluye junto con los paquetes de la aplicación. La publicación estable requiere revisar esos mismos archivos antes de cambiar el canal.

- **Windows.** Ejecuta `pwsh -File scripts/Build-Windows.ps1 -CandidateVersion 3.1.1-rc.1 -Verify`. Una vez integrada la revisión en main, ejecuta `store-msix.yml` con `3.1.1.0` y la identidad de Partner Center. Comprueba la apertura de .dint desde el explorador y el guardado tras actualizar.
- **Google Play.** Ejecuta `python scripts/prepare-android-store.py` para generar y verificar el AAB de `app.dinter.reader`. El modo `--check-only` revisa la compilación existente. Para preparar una entrega usa `--sign` con el almacén, el alias, las dos contraseñas y la huella SHA-256 del certificado de subida en `DINTER_PLAY_KEYSTORE`, `DINTER_PLAY_ALIAS`, `DINTER_PLAY_STORE_PASS`, `DINTER_PLAY_KEY_PASS` y `DINTER_PLAY_CERT_SHA256`. Sube únicamente el resultado verificado de `artifacts/play` a una pista interna. La Preview y la beta tienen otras identidades.
- **Apple.** Ejecuta `ios-development.yml` para Mac Intel y Apple Silicon, iPhone y iPad. Verifica los ZIP extraídos en Mac y los simuladores. Firma y notariza la aplicación de Mac antes de distribuirla. Prepara el [archivo de iOS](../iOS/README.md) con la cuenta y el perfil correspondientes y verifica la instalación en dispositivos mediante TestFlight.
- **Aceptación.** En cada plataforma ofrecida comprueba apertura offline, edición y reapertura de los ejemplos, tipografía y controles en ventana estrecha, reproducción local, instalación limpia y actualización conservando los documentos. Repite la [prueba de autoría](../Tests/AgentChecks/README.md) con los proveedores disponibles. Registra las versiones, resultados y límites. Publica únicamente los paquetes de producto revisados.
