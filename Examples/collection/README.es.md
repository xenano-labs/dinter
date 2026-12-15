# Seis publicaciones para explorar en Dinter 3

[Read in English](README.md) · [Descargas y fuentes](../README.es.md) · [Instalar Dinter](../../README.es.md#descargar-dinter-300-preview)

Estas peticiones son puntos de partida para crear tus propios documentos. Para adaptar un ejemplo, abre el archivo en el editor o usa su manifiesto JSON con los recursos de la carpeta correspondiente. El agente puede ayudarte a cambiar el contenido. Para leer, basta con Dinter y el archivo.

## [El último pasajero de las 23:17](Passenger-es.json)

> Escribe un misterio breve en una estación de tren. Quiero que las pistas que encuentre el lector cambien el final.

Escucha el andén. Busca en la maleta y en el libro de salidas. Marca las dos pistas y deja la maleta para correr hacia el tren. Vuelve y desmarca una pista. El mismo gesto tiene ahora otra consecuencia. Firmar lleva a un tercer final.

**Cómo funciona.** Dos casillas y una decisión controlan tres pasajes excluyentes. La escena sonora también tiene descripción escrita. El lector anota los hallazgos y puede saltar al final desde el índice. Para un misterio más largo probaríamos registrar la visita a una escena dentro de la sesión y dejar que el autor oculte los desenlaces en el índice. Al reiniciar el relato deberían desaparecer todas las pistas.

## [Viaje al sistema solar](Solar-es.json)

> Prepara una clase de 45 minutos sobre los planetas. Que los alumnos experimenten con el viaje de la luz y puedan comprobar qué han aprendido.

Explora los ocho planetas. Cambia la distancia de 150 a 1440 millones de kilómetros. El tiempo aproximado pasa de 8,3 a 80 minutos. Contesta las tres preguntas y cambia una respuesta después de acertarlas todas.

**Cómo funciona.** El experimento utiliza una velocidad redondeada de 300 000 km/s. El cuestionario vuelve a calcular la puntuación y explica cada respuesta. Está pensado para practicar. Para distinguir un primer intento de las correcciones proponemos una acción voluntaria de entrega local. El alumno debería poder revisar dos intentos por separado sin enviar datos.

Las ilustraciones son interpretaciones artísticas. Las lecturas de la NASA sobre [el sistema solar](https://science.nasa.gov/solar-system/facts/), [la Tierra](https://science.nasa.gov/earth/facts/), [Marte](https://science.nasa.gov/mars/facts/) y [Saturno](https://science.nasa.gov/saturn/facts/) requieren conexión. La actividad funciona sin ellas.

## [La cocina de mi abuela](Kitchen-es.json)

> Convierte estas dos recetas en un cuaderno familiar. A veces somos cuatro y a veces doce. Quiero hacer una sola compra.

Elige seis comensales y ambos platos. La lista reúne las doce naranjas. Cambia a solo ensalada. Quedan seis naranjas y desaparece el yogur. Puedes guardar la lista y marcar los pasos de cada receta por separado.

**Cómo funciona.** Las cantidades dependen de los comensales. Cada menú activa un texto distinto para la compra. Con más recetas crece el número de combinaciones. Una lista que agrupara ingredientes por nombre y unidad permitiría añadir un tercer plato sin escribir cada combinación. La prueba sería sumar los gramos y mantener los mililitros en otra línea.

## [Dentro de la máquina](Machine-es.json)

> Enséñame cómo funciona una caja de música de papel y guíame si la tira avanza en silencio.

Elige A, B y C junto al esquema. Completa los cuatro pasos, escucha la melodía y prueba el diagnóstico. Indica si el problema continúa o se ha resuelto. Antes de cambiar de síntoma vuelve a «Aún no he probado».

**Cómo funciona.** El selector explica el dibujo por partes y los controles guían el diagnóstico de esta máquina ficticia. El plano es una imagen fija. Probaríamos zonas seleccionables con la misma descripción accesible desde el teclado y un reinicio de la respuesta al cambiar de síntoma. Tocar B y elegir B en la lista deberían mostrar la misma explicación.

## [Habitar · Colección Duna](Habitat-es.json)

> Diseña un catálogo para un sofá modular. Quiero saber si cabe en mi casa y qué costaría con el tejido y la entrega que elija.

Prueba tres plazas, lino natural y entrega. La tarifa ficticia da 1695 €. En un hueco de 220 cm faltan 40 cm. Con 260 cm cabe justo de ancho. Guarda la consulta si quieres enviarla por tu cuenta.

**Cómo funciona.** El ancho, el precio y el borrador cambian juntos. La foto siempre representa dos plazas en arcilla. Para previsualizar las variantes probaríamos vincular una imagen y su descripción a la selección de tejido y tamaño. Ambas deberían cambiar a la vez, también sin conexión.

## [Mirador de Lúmina](../insurance/Insurance-es.json)

> Ayúdame a comparar cuatro seguros de construcción. ¿Qué pasa si hay daños por agua o se retrasa el final de obra?

Escribe **50000** sin separadores y elige daños por agua. Compara las franquicias. En Calendario cambia el final previsto al 15 de abril de 2028. A Zenvora le faltan 15 días en lugar de 61. Prepara una consulta con las dudas que quieras aclarar.

**Cómo funciona.** Las tablas separan las condiciones, los límites y los cálculos. Por encima del límite la simulación deja la franquicia sin estimar. Todos los datos son ficticios. Para evitar errores al pegar cifras proponemos mostrar el importe interpretado antes de calcular y pedir aclaración si admite dos lecturas. Una entrada como «50.000» nunca debería cambiar de escala en silencio.

## Cómo comprobar los resultados

Desde la raíz del repositorio con el historial de Git disponible, ejecuta

```sh
python scripts/build-examples.py --output artifacts/examples
dotnet run --project Tests/AgentChecks -c Release -- --collection artifacts/examples
python scripts/release-assets.py output output/release --check-links
```

La primera prueba reconstruye el catálogo y comprueba los recursos. La segunda recorre las interacciones con el motor de lectura en ambos idiomas. La última coteja las descargas con las revisiones de Git y sus sumas SHA-256.

Un agente preparó y revisó estas publicaciones en varias pasadas. Para medir la creación a partir de una petición breve, inicia una conversación nueva con un proveedor conectado, aporta solo la petición y el material necesario y repite las pruebas de lectura sin enseñar la solución al agente. Registra el tiempo, las aclaraciones y las correcciones manuales. Las mejoras propuestas arriba quedan pendientes de esa evaluación.
