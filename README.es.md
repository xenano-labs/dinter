# Dinter

<img src="Viewer/Assets/Dinter.svg" width="72" height="72" alt="Logo de Dinter">

[Read in English](README.md)

## Imagina un documento que pueda hacer algo más que dejarse leer.

Crea historias que se puedan explorar, lecciones que respondan al alumno, manuales que guíen, catálogos que se adapten e informes que permitan experimentar.

Combina palabras, imágenes, sonido, vídeo, datos e interacción. Describe lo que imaginas y deja que tu agente te ayude a darle forma.

Compártelo todo en un único archivo. Ábrelo, explóralo y consérvalo, incluso sin conexión.

**Tu imaginación pone el límite.**

Para abrir un archivo `.dint` necesitas Dinter. Una vez instalado, puedes leer e interactuar sin cuenta, servidor ni proveedor de IA. Los enlaces a contenido externo sí requieren conexión.

## Descargar Dinter 3.0.0 Preview

| Plataforma | Descarga |
|---|---|
| Windows x64 | [Instalador EXE][windows] · [ZIP portátil][portable] |
| Linux basado en Debian | [DEB amd64][amd64] · [DEB arm64][arm64] |
| Android 8 o posterior de 64 bits | [APK de Dinter Preview][android] |

El APK actualiza Dinter Preview desde la versión 2.1.7 y se instala por separado de la beta. Las versiones para macOS, iOS y iPadOS siguen en desarrollo.

[Notas de la versión][release] · [Sumas SHA-256][checksums] · [Guía de compilación](docs/release.md)

## Seis formas de explorar un documento

Pulsa una imagen para descargar el ejemplo en español. Abre el archivo en Dinter 3.

| Ficción | Educación |
|---|---|
| [![El último pasajero de las 23:17](docs/screenshots/collection/Passenger-es.png)][passenger]<br>**[El último pasajero de las 23:17 · .dint][passenger]**<br>Escucha el andén, busca dos pistas y descubre tres finales posibles. | [![Viaje al sistema solar](docs/screenshots/collection/Solar-es.png)][solar]<br>**[Viaje al sistema solar · .dint][solar]**<br>Explora ocho planetas, mide el viaje de la luz y comprueba tus respuestas. |
| **Cocina** | **Manual de instrucciones** |
| [![La cocina de mi abuela](docs/screenshots/collection/Kitchen-es.png)][kitchen]<br>**[La cocina de mi abuela · .dint][kitchen]**<br>Elige los platos y los comensales para obtener tu lista de la compra. | [![Dentro de la máquina](docs/screenshots/collection/Machine-es.png)][machine]<br>**[Dentro de la máquina · .dint][machine]**<br>Explora el plano de una caja de música y escucha la melodía de prueba. |
| **Catálogo** | **Comparativa** |
| [![Habitar · Colección Duna](docs/screenshots/collection/Habitat-es.png)][habitat]<br>**[Habitar · Colección Duna · .dint][habitat]**<br>Mide tu salón, configura el sofá y comprueba si cabe y cuánto cuesta. | [![Mirador de Lúmina](docs/screenshots/insurance-es.png)][insurance]<br>**[Mirador de Lúmina · .dint][insurance]**<br>Simula un siniestro y compara cuatro ofertas ficticias para una obra. |

[Cómo se hicieron y qué probar en cada uno](Examples/collection/README.es.md) · [SHA-256](Examples/SHA256SUMS.txt)

## Crea tu primer documento

> Escribe un misterio breve en una estación de tren. Quiero que las pistas que encuentre el lector cambien el final.

1. Abre **Editor** y elige **Asistente** en escritorio o **IA** en Android. Conecta un modelo de Ollama, OpenAI, Anthropic o Google Gemini. Pega el texto o los datos y añade los archivos que necesites. Puedes empezar sin un documento previo.
2. Con un proveedor conectado puedes pedir una infografía con `/infographic`, un mapa de temas desplegables con `/mindmap` o una simulación con `/interactive`. Revisa qué información enviarás al proveedor y pulsa **Enviar**.
3. Pulsa **Ver propuesta** y decide si la aplicas. Ajusta el diseño en el lienzo, pide cambios en una sección o prueba las fórmulas. También puedes editar a mano sin configurar IA.
4. Prueba los controles en **Vista previa** y revisa los avisos de publicación. Usa **Guardar .dint** y comparte el archivo. Para reproducir audio o vídeo sin conexión, incluye los archivos WAV o MP4 en el documento.

Dinter recuerda tus preferencias de lectura en el dispositivo. Puedes exportar marcadores y decidir si guardas respuestas y notas protegidas.

[Guía de edición](docs/edicion.es.md) · [Proveedores, adjuntos y privacidad](docs/llm.es.md) · [Instrucciones para agentes externos](.agents/skills/dinter-documents/SKILL.md)

## Ejemplos para explorar

| Documento | Qué puedes probar |
|---|---|
| [Mirador de Lúmina][insurance] | Compara cuatro seguros, simula nueve tipos de siniestro y comprueba los plazos. |
| [Luz de patio][cinema] | Cambia la asistencia y el precio para cubrir los gastos de la sesión. |
| [Envíos][decision] | Prueba 40 envíos y un plazo de 3 días. Compara las rutas de 90 y 110 €. |
| [Equipos de campo][catalog] | Exige 15 horas de autonomía y comprueba por qué ningún equipo cumple el requisito. |
| [Energía solar][lesson] | Resuelve el ejercicio y comprueba la respuesta con el valor 36. |
| [Plazos de entrega][plazos] | Compara dos de las tres opciones y consulta la diferencia en días. |
| [Ladera Solar · .dint][ladera] | Filtra sectores, compara filas y escucha el audio incluido. |
| [Marea Norte · .dint][marea] · [PDF equivalente][marea-pdf] | Explora 27 coberturas de obra y compáralas. |
| [Campos interactivos · .dint][inputs] | Prueba campos tipados y filtros con iconos y ayuda. |
| [Seguimiento de lotes · .dint][lotes] | Explora datos de inventario y seguimiento. |
| [Rendimiento de procesos · .dint][procesos] | Consulta y compara medidas de duración. |
| [Manual de puesta en marcha · .dint][manual] | Recorre una lista de comprobación y el diagnóstico por pestañas. |
| [Dossier de proyectos Ribera · .dint][ribera] | Filtra una cartera de proyectos y consulta los indicadores y el gráfico de costes. |
| [Informe visual de energía · .dint][energia] | Explora un gráfico con valores positivos, negativos y ausentes. |

[Catálogo completo · 32 archivos y sus fuentes](Examples/README.es.md)

## SDK y herramientas para desarrolladores

[Descargar SDK 0.2.0 para Node.js y Python][sdk] · [Sumas SHA-256][checksums] · [Documentación del SDK](Sdk/README.es.md)

Crea, lee e inspecciona archivos `.dint` desde JavaScript, TypeScript o Python. El SDK incluye el esquema de los formatos v1, v2 y v3, ejemplos y una función para construir fórmulas. La [CLI de .NET](Tool/Program.cs) permite evaluar escenarios con `dinter evaluate` y revisar el documento con `dinter review` antes de distribuirlo. [Pruebas de autoría con agentes](Tests/AgentChecks/README.md)

## Proyecto y licencias

- [Compilar y contribuir](CONTRIBUTING.es.md) · [Informar de una vulnerabilidad](SECURITY.md#comunicar-un-problema-de-seguridad) · [Especificación del formato](Spec/ESPECIFICACION.md)
- [MPL 2.0](LICENSE) para el código y el esquema. [CC BY 4.0](Spec/LICENSE.md) para la documentación del formato. [Política de marca](TRADEMARKS.md).

[release]: https://github.com/xenano-labs/dinter/releases/tag/v3.0.0
[windows]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Dinter-Windows-x64-Setup-3.0.0.exe
[portable]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Dinter-Windows-x64-portable.zip
[amd64]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Dinter-Linux-amd64.deb
[arm64]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Dinter-Linux-arm64.deb
[android]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Dinter-Android-preview.apk
[checksums]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/SHA256SUMS.txt
[lotes]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Seguimiento-Lotes.dint
[procesos]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Rendimiento-Procesos.dint
[manual]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Manual-Puesta-en-Marcha.dint
[ribera]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Dossier-Ribera.dint
[energia]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Informe-Energia.dint
[ladera]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Ladera-Solar.es.dint
[marea]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Marea-Norte.es.dint
[marea-pdf]: https://github.com/xenano-labs/dinter/releases/download/dinter-2.1.5-preview/Marea-Norte.es.pdf
[inputs]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Inputs.es.dint
[cinema]: https://raw.githubusercontent.com/xenano-labs/dinter/0e239b4d14f5990cde211907db3efb63738217cf/Examples/v3/Cinema-es.dint
[decision]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Decision-es.dint
[catalog]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Catalog-es.dint
[lesson]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Lesson-es.dint
[plazos]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Plazos-de-entrega.dint
[sdk]: https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Dinter-SDK-0.2.0.zip

[passenger]: https://raw.githubusercontent.com/xenano-labs/dinter/0e239b4d14f5990cde211907db3efb63738217cf/Examples/collection/Passenger-es.dint
[solar]: https://raw.githubusercontent.com/xenano-labs/dinter/0e239b4d14f5990cde211907db3efb63738217cf/Examples/collection/Solar-es.dint
[kitchen]: https://raw.githubusercontent.com/xenano-labs/dinter/0e239b4d14f5990cde211907db3efb63738217cf/Examples/collection/Kitchen-es.dint
[machine]: https://raw.githubusercontent.com/xenano-labs/dinter/0e239b4d14f5990cde211907db3efb63738217cf/Examples/collection/Machine-es.dint
[habitat]: https://raw.githubusercontent.com/xenano-labs/dinter/0e239b4d14f5990cde211907db3efb63738217cf/Examples/collection/Habitat-es.dint
[insurance]: https://raw.githubusercontent.com/xenano-labs/dinter/0e239b4d14f5990cde211907db3efb63738217cf/Examples/insurance/Insurance-es.dint
