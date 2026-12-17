# Build and verify Dinter · Compilar y verificar Dinter

The local build defaults come from [Directory.Build.props](../Directory.Build.props). Dinter 3 opens v1, v2 and v3 documents. The format version is independent of the product version.

Los valores predeterminados para compilar en local están en [Directory.Build.props](../Directory.Build.props). Dinter 3 abre formatos v1, v2 y v3. La versión del formato es independiente de la del producto.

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

Android publishes under its existing application ID. Use the existing beta signing identity to upgrade a beta installation. The public APK uses a separate application ID. For iOS and iPadOS, see the [build and signing instructions](../iOS/README.md).

Android conserva su identificador de aplicación. Usa la identidad de firma de la beta existente para actualizar una instalación beta. El APK público de Android usa un identificador separado. Para iOS y iPadOS, consulta [la compilación y firma](../iOS/README.md).

Tagged CI builds publish the Android beta APK when the repository has all four signing secrets for the existing key: `DINTER_ANDROID_KEYSTORE_BASE64`, `DINTER_ANDROID_KEY_ALIAS`, `DINTER_ANDROID_STORE_PASSWORD` and `DINTER_ANDROID_KEY_PASSWORD`. The build verifies the APK signature before attaching it.

Las compilaciones de etiquetas adjuntan el APK beta si el repositorio tiene configurados esos cuatro secretos para la clave existente. El workflow verifica la firma del APK antes de adjuntarlo.

Keep the Android application ID `app.dinter.preview` and signing key used since 2.1.7 so installed apps can update. Tagged builds require `DINTER_ANDROID_PREVIEW_KEYSTORE_BASE64` and `DINTER_ANDROID_PREVIEW_STORE_PASSWORD`. CI checks the application ID, both version numbers and the pinned certificate. The Windows signing script uses the existing DPAPI recovery file and verifies the same certificate. [Certificate fingerprint](../Android/preview-cert.sha256) · [Local signing script](../scripts/Build-AndroidPreview.ps1)

Conserva el identificador de Android `app.dinter.preview` y la firma que se usan desde la 2.1.7 para que las instalaciones existentes se puedan actualizar. La compilación de etiquetas exige `DINTER_ANDROID_PREVIEW_KEYSTORE_BASE64` y `DINTER_ANDROID_PREVIEW_STORE_PASSWORD`. Comprueba el identificador de aplicación, ambos números de versión y el certificado fijado. El script de Windows usa el archivo de recuperación DPAPI existente y verifica el mismo certificado. [Huella del certificado](../Android/preview-cert.sha256) · [Script de firma local](../scripts/Build-AndroidPreview.ps1)

## Release assets · Archivos de publicación

CI installs each Linux DEB, verifies the provider selector and creates, edits, saves and reopens a sample document. CI also builds a Windows MSIX with a preview identity and an Android verification APK (`app.dinter.reader.verification`). The public Android APK comes from the release signing step or from the local signing script.

CI instala cada DEB de Linux, comprueba el selector de proveedores y crea, edita, guarda y vuelve a abrir un documento de prueba. CI también construye un MSIX de Windows con identidad de prueba y un APK de verificación de Android (`app.dinter.reader.verification`). El APK público de Android se genera al firmar la publicación o mediante el script de firma local.

The iOS simulator runs only through the [manual development workflow](../.github/workflows/ios-development.yml), independently of pull requests and releases.

El simulador de iOS se ejecuta mediante el [workflow manual de desarrollo](../.github/workflows/ios-development.yml), de forma independiente de los pull requests y las publicaciones.

## Publish Dinter · Publicar Dinter

1. Merge the reviewed product PR into `main`. Keep the permanent download names. There is no separate version or documentation PR.
2. When ready, choose **Actions → Publish Dinter → Run workflow → main** or run `gh workflow run release.yml --ref main`. A merge alone runs CI.
3. The [workflow](../.github/workflows/release.yml) checks the Latest inventory against GitHub's SHA-256 digest. It advances the product and SDK patch versions and the Android build number. Higher source versions set a minimum for intentional minor or major upgrades. Every build uses the same values in a temporary checkout. The published `assets.json` records `version`, `sdkVersion` and `build`.
4. After the build and signing checks, the workflow tags the reviewed commit, verifies the draft and downloads every candidate file anonymously before switching Latest. Manual release tags remain supported. Beta tags stay in draft.
5. The workflow retries delayed redirects and temporary download errors individually for up to 585 seconds of waiting per URL. Tagged file corruption or an incorrect inventory digest stops verification. If the delay persists, rerun only the failed `downloads` job. It checks the same inventory and skips promotion if already Latest.

1. Fusiona la PR de producto revisada en `main`. Conserva los nombres permanentes de las descargas. No hace falta otra PR para cambiar versiones o enlaces.
2. Cuando quieras publicar, selecciona **Actions → Publish Dinter → Run workflow → main** o ejecuta `gh workflow run release.yml --ref main`. La fusión por sí sola ejecuta las pruebas.
3. El [flujo](../.github/workflows/release.yml) coteja el inventario de Latest con la huella SHA-256 de GitHub. Incrementa el tercer número de Dinter y del SDK y el número de compilación de Android. Para un cambio de versión mayor o menor se puede fijar un mínimo superior en el código. Cada entorno de compilación aplica los mismos valores en una copia temporal. El archivo publicado `assets.json` registra `version`, `sdkVersion` y `build`.
4. Tras compilar y verificar la firma, el flujo etiqueta el commit revisado, verifica el borrador y descarga todos los archivos de la candidata sin credenciales antes de cambiar Latest. También se admiten etiquetas manuales. Las beta quedan en borrador.
5. Si una redirección tarda en actualizarse o falla la red, el flujo reintenta cada descarga afectada con un máximo de 585 segundos de espera por URL. Un archivo corrupto en la etiqueta o una huella de inventario incorrecta detienen la verificación. Si persiste el retraso, vuelve a ejecutar solo la tarea fallida `downloads`. Comprueba el mismo inventario y omite la promoción si esa versión ya es Latest.

## Candidatas y tiendas

La candidata se prepara desde una revisión concreta. El flujo de etiquetas crea un borrador preliminar y comprueba los archivos y sus huellas. El SDK se incluye junto con los paquetes de la aplicación. La publicación estable requiere revisar esos mismos archivos antes de cambiar el canal.

- **Windows.** Ejecuta `pwsh -File scripts/Build-Windows.ps1 -CandidateVersion 3.1.1-rc.1 -Verify`. Una vez integrada la revisión en main, ejecuta `store-msix.yml` con `3.1.1.0` y la identidad de Partner Center. Comprueba la apertura de .dint desde el explorador y el guardado tras actualizar.
- **Google Play.** Ejecuta `python scripts/prepare-android-store.py` para generar y verificar el AAB de `app.dinter.reader`. El modo `--check-only` revisa la compilación existente. Para preparar una entrega usa `--sign` con el almacén, el alias, las dos contraseñas y la huella SHA-256 del certificado de subida en `DINTER_PLAY_KEYSTORE`, `DINTER_PLAY_ALIAS`, `DINTER_PLAY_STORE_PASS`, `DINTER_PLAY_KEY_PASS` y `DINTER_PLAY_CERT_SHA256`. Sube únicamente el resultado verificado de `artifacts/play` a una pista interna. El APK público y la beta tienen otras identidades.
- **Apple.** Ejecuta `ios-development.yml` para Mac Intel y Apple Silicon, iPhone y iPad. Verifica los ZIP extraídos en Mac y los simuladores. Firma y notariza la aplicación de Mac antes de distribuirla. Prepara el [archivo de iOS](../iOS/README.md) con la cuenta y el perfil correspondientes y verifica la instalación en dispositivos mediante TestFlight.
- **Aceptación.** En cada plataforma ofrecida comprueba apertura offline, edición y reapertura de los ejemplos, tipografía y controles en ventana estrecha, reproducción local, instalación limpia y actualización conservando los documentos. Repite la [prueba de autoría](../Tests/AgentChecks/README.md) con los proveedores disponibles. Registra las versiones, resultados y límites. Publica únicamente los paquetes de producto revisados.
