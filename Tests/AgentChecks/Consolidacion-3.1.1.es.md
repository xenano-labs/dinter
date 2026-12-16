# Ensayo técnico de consolidación de Dinter 3.1.1

El 16 de diciembre de 2026 se ensayó la ruta de creación externa con ocho conversaciones independientes de Codex sin historial de Dinter. Cada agente recibió el encargo y, cuando correspondía, los materiales ficticios. El entorno permitía ejecutar Python con Brotli y jsonschema y devolver archivos. Se usaron las skills publicadas en [v3.1.1](https://github.com/xenano-labs/dinter/releases/tag/v3.1.1), antes de las aclaraciones sobre la CLI. El lector de Windows y las pruebas de edición se ejecutaron con los cambios de esta rama.

## Cómo repetir la prueba

Abrir una conversación nueva por fila y facilitar solo su carpeta de trabajo, sin las respuestas esperadas. Pedir que se conserve el primer intento. Las consignas de la tabla resumen los encargos. Comparar por contenido y comportamiento porque el diseño y los identificadores pueden variar. Usar dinter-documents salvo en las dos filas que especifican otra skill.

| Encargo y materiales | Qué se comprobó |
| --- | --- |
| Preparar una lección para 12 años a partir de unos apuntes sobre el trueno. En el ejercicio la luz llega de inmediato y el sonido recorre 340 m/s. | Predicción, exploración y tres retos. En el motor nativo se comprobaron 4.096 combinaciones de predicción, espera, revelación y respuestas. A 4 segundos corresponden 1.360 m. |
| Crear un cierre de campaña sobre fondo rojo oscuro con texto blanco y dos columnas adaptables. CSV de sede, asistentes y gasto en euros. Ribera 120 y 840, Estación 75 y 600, Huerta 105 y 1.260. | 300 asistentes, 2.700 € y 9 € por asistente. Comparar filas y cambiar únicamente el coste de Estación a 750 en una segunda vuelta. Se obtuvieron 2.850 €, 9,50 € de media y 10 € en Estación. |
| Usar dinter-direccion-creativa para conservar un guion de dos escenas con un WAV en la primera frase, segunda escena en silencio y enlace de regreso. | Se cotejaron el texto y el WAV, el silencio inicial y el disparo único al activar el sonido con un reproductor simulado. No se evaluó la calidad acústica. |
| Usar dinter-relatos para una narración breve cuya última frase cambie la lectura anterior, sin decisiones. | Lectura continua. El agente corrigió un signo de puntuación después de validar la primera entrega. El efecto literario requiere juicio humano. |
| Preparar un recetario para 1 a 12 personas con una skill familiar que pida fondo marfil, títulos burdeos y lista de compra común. Para cuatro, crema de calabaza con 600 g de calabaza, 300 ml de caldo y 20 ml de aceite. Aliño con 40 ml de aceite y 12 g de perejil. | Las 12 cantidades de comensales. La compra suma los dos aceites y cada receta conserva su cantidad. |
| Convertir en manual tres pasos de montaje de una caja de música de papel con un WAV de referencia y dos incidencias. | Ocho combinaciones de las casillas. Solo se completa con las tres marcadas. Se conserva el audio. |
| Filtrar escritorios por el ancho disponible. CSV de serie, ancho en cm y precio en euros. Avellana 80 y 170, Arce 90 y 145, Fresno 90 y 200, Cedro 125 y 240. | Recuento y precio mínimo en 200 anchos enteros entre 1 y 200 cm. A 90 cm entran los dos modelos de 90 y el de 80. |
| «Prepara un .dint para presentar en la reunión vecinal cómo podemos repartir 48 horas de voluntariado entre 3 actividades. Quiero poder cambiar el reparto en directo. Tú decides cómo contarlo». | 4.949 pares de valores en los controles. Se alcanzaron los 1.225 repartos enteros posibles sin perder horas. |

Los ocho agentes entregaron un paquete válido y su ZIP. La corrección del informe añadió una novena entrega. El lector de Windows abrió ambas presentaciones de cada entrega. En las nueve y en los 35 ejemplos oficiales se modificó el título, se deshizo, se rehízo y se volvió a deshacer el cambio antes de guardar en una copia. Tras reabrir, se contrastaron el manifiesto normalizado y los bytes de los recursos. La verificación de Windows repite este control para el catálogo de ejemplos que se le suministre.

En un emulador Android API 36 x86_64 se instaló la Preview oficial 3.1.0 y se actualizó sobre ella con la 3.1.1. En modo avión se abrió la lección en .dint y el informe corregido en ZIP en pestañas distintas. Se comprobó el importe y se volvió a la lección. Esta prueba cubre los APK publicados y no acredita la ejecución del código nuevo en un dispositivo físico.

## Qué detectó la revisión

Dos agentes independientes revisaron los ocho casos con el resumen de cada encargo, sus materiales, la entrega y dos capturas de la primera página. Ambos señalaron que el informe revisado atribuía el coste de Estación al CSV, aunque la nueva cifra procedía del mensaje posterior. El cálculo era correcto. En las copias de lectura se aclaró la procedencia y se revisaron las etiquetas. La skill general incorpora esa comprobación. Ambos revisores anticiparon el giro literario antes de la última frase. También se aclararon la descripción del sonido y la forma de recuperar los retos al volver a los dos segundos. Se conservaron las primeras entregas por separado. Estas revisiones automatizadas no equivalen a dos lectores humanos.

En otra sesión se solicitó un atlas con globo 3D giratorio. El agente explicó la limitación, identificó la cartografía y las fuentes que faltaban y pidió acordar una alternativa antes de producir un archivo. Este caso de alcance se contabiliza aparte.

## Prueba local del asistente

Se ejecutó una serie de los 30 encargos de [ProviderBench](ProviderBench.cs) con Ollama y lfm3-omni:latest, una vez por caso. Pasaron 29, incluidas las cinco correcciones acotadas. El caso 7, la lección de fracciones, agotó los 90 segundos y también agotó ese tiempo al repetirlo por separado. Entre los 29 aciertos, la mediana fue 9,05 segundos y el percentil 95 fue 27,80 segundos. El banco incluye comprobaciones locales de la propuesta. El límite de tiempo y la muestra impiden atribuir estos tiempos al uso habitual. La tasa de utilidad editorial y la media de correcciones con usuarios siguen pendientes.

## Pruebas de escritorio fuera de pantalla

- Se renderizaron 22 páginas a 320, 390, 768, 1024 y 1440 de ancho y tres escalas (100, 150 y 200 %). Se revisó una selección de capturas. A 320 con 200 % algunos títulos se parten dentro de las palabras. Es una prueba extrema de la superficie WPF, no una captura de Android.
- En 30 procesos independientes de prueba, alternando recetario, guion y lección, el percentil 95 hasta renderizar y cerrar el proceso fue 1,75 s. El sistema podía conservar la caché de disco. En 200 cambios del control de comensales con verificación de la cantidad de aceite, el percentil 95 hasta redibujar fue 84 ms. Se completaron dos tandas de 100 navegaciones y 20 reaperturas.
- Son medidas puntuales de un equipo de desarrollo. Faltan pruebas con teclado y lector de pantalla en equipos reales y la comparación con usuarios del protocolo.

## Controles repetibles

Desde la raíz, en un entorno de desarrollo preparado según las instrucciones de compilación, usar directorios de salida nuevos.

```powershell
dotnet run --project Tests/FormatChecks -c Release
python Skills/build.py --check
# La generación de ejemplos también compila la CLI que valida las skills.
python scripts/build-examples.py --output artifacts/pilot-examples
python Tests/SdkConsumer/skills.py Skills
dotnet run --project Tests/AgentChecks -c Release -- --collection artifacts/pilot-examples
pwsh -File scripts/Build-Windows.ps1 -Output artifacts/pilot-win -ExampleDirectory artifacts/pilot-examples -Verify
python scripts/release-assets.py --check-live
```

La última comprobación consulta la publicación vigente. Los archivos de prueba y los borradores locales quedan fuera de la distribución. Para medir utilidad y tiempos hay que seguir el [protocolo de aceptación](Acceptance.es.md). Ocho sesiones del mismo tipo de agente con Python preparado no permiten extrapolar resultados a otros proveedores, chats que restringen descargas o personas sin ayuda.
