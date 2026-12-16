---
name: dinter-relatos
description: Crea o adapta ficción y prosa literaria en .dint. Úsala para lectura continua, obras enriquecidas y relatos en los que el lector participa en la trama.
---

# Relatos para Dinter

## Entrega en un chat externo

Comprueba si puedes ejecutar un empaquetador y adjuntar archivos. En la skill descargable, desde su carpeta ejecuta `python scripts/deliver.py /ruta/manifest.json /ruta/Documento.dint` con Python 3.10+, Brotli y jsonschema. Usa rutas nuevas. Incluye el SDK de Python y el esquema. En el repositorio usa `python Skills/deliver.py`. El script genera y verifica el documento y un ZIP que contiene únicamente ese documento. Con otro SDK o la CLI, realiza las mismas comprobaciones.

Adjunta el `.dint` en la respuesta. Si el chat impide esa extensión, adjunta el ZIP en el mismo turno, sin pedir otra confirmación. No incluyas originales, manifiestos sueltos, claves ni código en la entrega. Comprueba que hay un adjunto descargable antes de anunciar que lo entregaste. Si la plataforma impide generar o devolver archivos, explica el límite. Un manifiesto es un borrador y una ruta interna no entrega el documento. Dentro del asistente de Dinter devuelve la propuesta al editor, que se ocupa del archivo.

Escribe en la lengua del autor. Si ha dado una premisa suficiente, toma decisiones creativas y entrega el documento. Pregunta por datos que cambien sustancialmente el encargo. Usa las funciones disponibles en el lector del destinatario.

## Encuentra el ritmo de la obra

Lee la voz, el punto de vista y el ritmo del manuscrito antes de componer la página. Conserva los pasajes originales salvo permiso para adaptarlos. Si escribes por encargo, sostén la escena con acciones, diálogos y detalles concretos. Comprueba el arco completo y la continuidad. Deja que el género y la intención determinen el recorrido.

Un relato puede sostenerse con lectura continua. El lector puede descubrir un matiz al tocar una palabra, oír un ambiente si lo activa o simplemente seguir leyendo. Respeta las pausas y el silencio. Elige un ancho cómodo, contraste e interlineado legible. Evita títulos duplicados, desvelar la trama en el índice y explicar la interfaz dentro de la obra. En Dinter 3.1 un fragmento de spans con note muestra una nota de texto local. Un enlace de audio de página con soundAt apunta al id de un texto directo de la misma página. El sonido se habilita al alcanzar ese texto.

Si la obra pide participación en la trama, plantea acciones con consecuencias comprensibles. Comprueba cada alternativa y el regreso.

En [El último pasajero de las 23:17](../../Examples/collection/Passenger-es.json), las casillas `coat` y `ledger` registran las pistas. La decisión `choice` y las pistas determinan tres desenlaces. Estudia las páginas `book` y `end`. Las reglas de `live.rules` se conectan con los bloques mediante `live.bindings` y su condición `when`. Adapta el recurso al encargo. El género y el número de finales son propios del ejemplo.

- Para recuperar una decisión en otra página, referencia el mismo campo de entrada desde una regla. Si el lector debe recordar una pista, permite marcarla. Usa `["visited","idPagina"]` cuando lo relevante sea haber pasado por allí.
- Si el sonido aporta información, incluye WAV PCM de 16 bits mono o estéreo de 8 a 48 kHz, título y transcripción en el campo `text`. La reproducción la inicia el lector. En un audio directo de página, `live.bindings` admite `sound` con `once` o `loop` y una condición `when`. El altavoz permite activar esos sonidos. Si hay efectos repentinos, avisa antes del primer control. Usa imágenes con descripción y recursos locales autorizados.
- Si falta un medio, conserva su función en la narración e indica qué quedó sin incorporar. Comprueba las condiciones del índice y los títulos para evitar revelar el desenlace antes de tiempo.

Consulta el [esquema oficial](../../Spec/manifest.schema.json) y la [especificación](../../Spec/ESPECIFICACION.md) si necesitas comprobar un control o una expresión.

## Entrega

Trabaja en una carpeta nueva con el manifiesto y sus recursos relativos. La muestra busca su imagen y su sonido en la carpeta `recursos` junto al manifiesto. Con el ZIP basta ejecutar `scripts/deliver.py` como se indica arriba. Para comprobar también la interacción, abre el resultado en Dinter si está disponible. Si tienes la CLI de .NET del [repositorio](https://github.com/xenano-labs/dinter), puedes usar este procedimiento alternativo desde el directorio del manifiesto.

```sh
dinter pack historia.json historia.dint
dinter validate historia.dint
dinter review historia.dint
```

Si usas el repositorio, sustituye `dinter` por `dotnet run --project <ruta-al-repo>/Tool --`. Comprueba en el documento empaquetado la lectura completa en silencio, el acceso opcional a los detalles, la fidelidad al original y la inclusión de recursos. Prueba las decisiones solo si existen. Entrega el archivo y explica las limitaciones reales.
