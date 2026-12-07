# Dinter para iOS

Visor de archivos `.dinter` para iPhone y iPad. Usa el mismo lector que la edición de macOS y Linux. Incluye la declaración del tipo de documento para abrirlo desde Archivos y el selector **Abrir documento** dentro de la aplicación.

## Compilar en un Mac

Instala el SDK de .NET 11 y la versión de Xcode compatible con la carga de trabajo de iOS. Ejecuta los comandos desde esta carpeta.

```sh
dotnet workload restore Dinter.iOS.csproj
dotnet build Dinter.iOS.csproj -c Debug -r iossimulator-arm64
```

En un Mac Intel, usa `iossimulator-x64`. Para probar el visor, importa `Ladera-Solar.dinter` desde Archivos y selecciona **En revisión** en **Producción**. El total debe pasar de 776 a 223 MWh.

## Generar el paquete para un dispositivo

El identificador de la aplicación es `app.dinter.reader`. Usa un certificado y perfil de aprovisionamiento válidos para ese identificador y para el canal de distribución elegido.

```sh
dotnet publish Dinter.iOS.csproj -c Release -r ios-arm64 -p:BuildIpa=true -p:ArchiveOnBuild=true -p:CodesignKey="CERTIFICADO" -p:CodesignProvision="PERFIL"
```
