# Prueba de autoría con las skills portátiles

## Tres encargos en Codex

Cada sesión de Codex CLI 0.153.4 con OpenAI empezó sin historial en una carpeta independiente con un solo ZIP de Dinter extraído en `.agents/skills/`. Python tenía Brotli y jsonschema. Se pidió trabajar con los archivos locales, sin buscar recursos en internet, y entregar tanto el documento como el ZIP.

| Skill | Encargo | Resultado comprobado |
|---|---|---|
| dinter-documents | «Quiero un .dint en español para que alguien descubra por qué cambia el aspecto de la Luna a lo largo del mes. Sorpréndeme». | «¿Quién se está comiendo la Luna?» contiene ocho páginas y 17 recursos. Al evaluar la página del laboratorio con cada valor de fase de 0 a 7, el motor mostró únicamente la órbita y el detalle correspondientes entre los ocho pares posibles. |
| dinter-relatos | Microficción sobre una fotógrafa que perdió todos los negativos. Lectura continua y primera frase literal. | «El borde» empieza por «De aquel verano solo queda el borde blanco.» y contiene una página de texto sin elecciones. |
| dinter-direccion-creativa | Dos salas de un museo del ferrocarril con título, imagen y sonido indicados. | «La última vía» conserva el título y sitúa la imagen nocturna en la primera página y el audio del andén en la segunda. |

La CLI validó los tres documentos. Cada ZIP contenía un solo archivo idéntico al original. Estas pruebas comprueban estructura, entrega local y comportamientos concretos. Quedan fuera la valoración visual, la escucha y la descarga de adjuntos en chats.

En un ensayo anterior pedimos comparar plazos y penalizamos la ausencia de un control concreto. El encargo admitía otras soluciones. La prueba de tabla ahora pide expresamente ordenación y comparación de filas. El evaluador también distingue una diferencia entre dos plazos de un plazo absoluto.

## Asistente del editor

Ejecutamos los casos 1, 8, 22 y 26 de `ProviderBench` con `lfm3-omni:latest` en Ollama local. Pasaron la lección y la corrección del título. El modelo no entregó una propuesta válida para la tabla y omitió la imagen en el caso 22. Estas pruebas evalúan el flujo de propuestas del editor. El modelo local no ejecutó el empaquetador de las skills. Al repetir solo los dos casos fallidos con `qwen3-vl:2b`, ambos superaron el límite de 90 segundos de la prueba.

Las dos rutas compatibles con OpenAI (Chat Completions y Responses) consultaron el catálogo local de Ollama y respondieron correctamente a una suma. Las pruebas de los demás servicios usan respuestas simuladas para verificar el tratamiento de propuestas, permisos de imágenes, límites de salida y truncamiento.

## Alcance

`Tests/SdkConsumer/skills.py` extrae cada skill en las cinco rutas documentadas. En cada ruta ejecuta el empaquetador incluido, valida el documento con la CLI y compara sus bytes con los del ZIP de entrega. Una vez por skill, desde la copia de Codex (`.agents/skills`), comprueba los enlaces locales de todos los archivos Markdown y empaqueta los ejemplos de campos en español e inglés. Quedan pendientes las sesiones reales en OpenCode, Claude Code, OpenClaw y Hermes Agent y el acceso a los nuevos proveedores de pago.
