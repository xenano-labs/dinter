[Read in English](CONTRIBUTING.md)

# Cómo contribuir a Dinter

Dinter es un proyecto personal que mantengo en mi tiempo libre. Puedo tardar en responder, revisar una propuesta o publicar una versión. Quiero reunir una comunidad que desarrolle nuevas formas de crear, leer y compartir documentos interactivos. Puedes contribuir con código, diseño, idiomas, accesibilidad, ejemplos o pruebas.

## Tu primera contribución

1. Revisa las [incidencias abiertas](https://github.com/xenano-labs/dinter/issues). Para cambios grandes, abre primero una incidencia con un ejemplo concreto para que la comunidad pueda valorar su efecto en el formato y los visores.
2. Crea un fork y una rama y limita cada propuesta a un cambio concreto. Usa datos sintéticos en ejemplos, capturas y pruebas.
3. Compila los proyectos que cambies y ejecuta **dotnet run --project Tests/FormatChecks**. Si modificas el formato, incluye un ejemplo de compatibilidad y actualiza la especificación en ambos idiomas.
4. Abre un pull request explicando qué cambia para el usuario y en qué plataformas lo has probado. Si una revisión o prueba pide cambios, puedes solicitar ayuda o aclaraciones.

## Colaboración y revisión

- Debate los cambios con respeto y basa los comentarios en el comportamiento, la especificación o las pruebas. La persona responsable puede moderar ataques personales, acoso, spam y publicación de información privada.
- Puedes contribuir desde un fork. El acceso de escritura se concede a quienes mantienen partes concretas del proyecto. Abre un pull request acotado e indica qué plataformas y casos has comprobado.
- La rama protegida `main` requiere la aprobación de un responsable del código sobre los cambios actuales, las comprobaciones configuradas en verde y los hilos de revisión resueltos. La persona responsable revisa las correcciones propuestas por personas o bots antes de fusionarlas.
- Indica en el pull request los cambios que afecten a la seguridad y aporta pruebas seguras de los cambios en analizadores, acceso a archivos, dependencias, permisos o publicación. Comunica las vulnerabilidades y los detalles sensibles por el [canal privado de seguridad](SECURITY.md#comunicar-un-problema-de-seguridad).
- Usa datos sintéticos. Antes de subir cambios, comprueba que no contengan secretos, material de firma, documentos privados ni datos personales. Si publicas alguno por error, comunícalo por el canal privado para poder actuar cuanto antes.

## Mantener al día la skill de creación

Revisa [`$dinter-documents`](.agents/skills/dinter-documents/SKILL.md) antes de publicar una versión mayor o cuando un cambio afecte de forma sustancial al formato, a los controles disponibles o al flujo de uso de la CLI. Contrasta sus instrucciones con la especificación, la CLI y los ejemplos, y corrige las que hayan quedado desactualizadas. Los arreglos rutinarios y los cambios visuales normalmente no requieren editar la skill.

## Traducciones

El texto de la interfaz está en catálogos .resx en **Core/Localization**. Añade un catálogo **Strings.<idioma>.resx** y reutiliza las claves existentes. El catálogo inglés se usa cuando falta una traducción. Para ofrecer el idioma en móviles, actualiza también la declaración de idiomas de la plataforma. En escritorio puedes fijar **DINTER_LANGUAGE** antes de iniciar el visor para comprobar una traducción. Los textos de los documentos y los ejemplos se preparan aparte.

## Compilación local

En Windows, ejecuta `./scripts/Build-Windows.ps1 -Verify` desde PowerShell 7.3 o posterior (`pwsh`) para comprobar el editor, el lector y el instalador, y generar el EXE y el ZIP portátil. [Procedimiento de publicación](docs/release.md)

| Componente | Comando o entrada |
|---|---|
| Núcleo, CLI y pruebas del formato | **dotnet run --project Tests/FormatChecks** |
| Visor e importador HTML de Windows | **dotnet build Unified/Unified.csproj -c Release** desde Windows |
| Visor de Linux y macOS | **dotnet run --project Desktop** desde una plataforma compatible |
| Android | Desde **Android**, ejecuta **dotnet workload restore** y **dotnet build -c Release**. Necesitas el SDK de Android y un JDK compatible. |
| iOS | Sigue las [instrucciones de iOS](iOS/README.md) desde un Mac con una versión de Xcode compatible. |

Las versiones del SDK están en los **global.json** de la raíz y de cada sistema móvil. Ejecuta los comandos de móvil desde la carpeta del proyecto correspondiente. Usa la [política de seguridad](SECURITY.md) para comunicar vulnerabilidades de forma privada.
