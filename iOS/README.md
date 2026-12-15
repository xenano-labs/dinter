# Dinter para iOS

Editor y lector de archivos `.dint` para iPhone y iPad. Abre un documento desde Archivos o crea uno con **Editor**. Elige un servicio en **Proveedor de IA** para habilitar la creación asistida. Los atajos de composición aparecen al conectar el proveedor. Dinter guarda las claves en el llavero del dispositivo y exporta el documento mediante el selector de Archivos de iOS.

## Compilar en un Mac

Instala el SDK de .NET 11 y Xcode 27.2. El conjunto de cargas de trabajo se fija en [global.json](global.json). Si tienes varias versiones de Xcode, selecciona 27.2 para la compilación. CI usa la imagen de Xcode 27 para Apple Silicon. Ejecuta los comandos desde esta carpeta.

```sh
dotnet workload restore Dinter.iOS.csproj
dotnet build Dinter.iOS.csproj -c Debug -r iossimulator-arm64
```

En un Mac Intel, usa `iossimulator-x64`. Para probar el visor, importa `Ladera-Solar.dint` desde Archivos y selecciona **En revisión** en **Producción**. El total debe pasar de 776 a 223 MWh.

## Generar el paquete para un dispositivo

El identificador de la aplicación es `app.dinter.reader`. Usa un certificado y perfil de aprovisionamiento válidos para ese identificador y para el canal de distribución elegido.

```sh
dotnet publish Dinter.iOS.csproj -c Release -r ios-arm64 -p:BuildIpa=true -p:ArchiveOnBuild=true -p:CodesignKey="CERTIFICADO" -p:CodesignProvision="PERFIL"
```
