---
name: dinter-relatos
description: Crea o adapta relatos interactivos en archivos .dint de Dinter 3, con decisiones, pistas visuales o sonoras y desenlaces que responden al lector. Úsala cuando se pida ficción para Dinter.
---

# Relatos para Dinter

Escribe en la lengua del autor. Si ha dado una premisa suficiente, toma decisiones creativas y entrega el documento. Pregunta por datos que cambien sustancialmente el encargo. Usa las funciones disponibles en el lector del destinatario.

## Decide qué cambia

Elige una acción del lector que tenga consecuencias en la historia. Escribe la escena antes de elegir los controles. Formula las opciones como acciones del personaje. Haz que el desenlace revele el sentido de una pista anterior. Mantén el argumento comprensible sin sonido.

En [El último pasajero de las 23:17](../../Examples/collection/Passenger-es.json), las casillas `coat` y `ledger` registran las pistas. La decisión `choice` y las pistas determinan tres desenlaces. Estudia las páginas `book` y `end`. Las reglas de `live.rules` se conectan con los bloques mediante `live.bindings` y su condición `when`. Adapta el recurso al encargo. El género y el número de finales son propios del ejemplo.

- Para recuperar una decisión en otra página, referencia el mismo campo de entrada desde una regla. Si el lector debe recordar una pista, permite marcarla. En Dinter 3.0.0 visitar una página por sí solo no activa una regla.
- Si el sonido aporta información, incluye WAV PCM de 16 bits mono o estéreo de 8 a 48 kHz, título y transcripción en el campo `text`. La reproducción la inicia el lector. Si el lector y la CLI admiten las extensiones en desarrollo, usa `["visited","idPagina"]` para recordar una visita. En un audio directo de página, `live.bindings` admite `sound` con `once` o `loop` y una condición `when`. El altavoz permite activar esos sonidos. En la Preview 3.0.0 usa audio manual y elecciones explícitas. Si hay efectos repentinos, avisa antes del primer control. Usa imágenes con descripción y recursos locales autorizados.
- Si falta un medio, conserva su función en la narración e indica qué quedó sin incorporar. Comprueba las condiciones del índice y los títulos para evitar revelar el desenlace antes de tiempo.

Consulta el [esquema oficial](../../Spec/manifest.schema.json) y la [especificación](../../Spec/ESPECIFICACION.md) si necesitas comprobar un control o una expresión.

## Entrega

Trabaja en una carpeta nueva con el manifiesto y sus recursos relativos. La muestra busca su imagen y su sonido en la carpeta `recursos` junto al manifiesto. Para empaquetar usa la CLI de Dinter 3 o su equivalente desde el [repositorio](https://github.com/xenano-labs/dinter). Por ejemplo, desde el directorio del manifiesto con la CLI disponible, ejecuta

```sh
dinter pack historia.json historia.dint
dinter validate historia.dint
dinter review historia.dint
```

Si usas el repositorio, sustituye `dinter` por `dotnet run --project <ruta-al-repo>/Tool --`. Comprueba en el documento empaquetado la primera lectura, cada respuesta, un cambio de opinión y la lectura silenciosa. Verifica que solo aparezca el desenlace que corresponde y que cada recurso esté incluido. Entrega el archivo con una instrucción breve para empezar, sin desvelar la sorpresa. Indica qué pruebas quedaron pendientes.
