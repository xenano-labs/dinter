# Evaluación de uso de Dinter 3

[Ensayo técnico de 3.1.1 con ocho agentes sin contexto](Consolidacion-3.1.1.es.md)

Separar los fallos técnicos, la corrección del contenido y la utilidad para el lector. Registrar versión, plataforma, lector, modelo, estado de conexión y huella de cada muestra. Usar material ficticio, sin datos de clientes.

## Prueba de autoría

Ejecutar el [banco local](README.md) con tres repeticiones por encargo. Asignar identificadores aleatorios a los archivos antes de entregar a dos revisores independientes el encargo, los adjuntos y el resultado. Para cada resultado, ambos anotan por separado los hechos ausentes o inventados, la utilidad de la interacción, la legibilidad y el tiempo para corregirlo. Un resultado útil permite resolver la tarea solicitada, respeta hechos y unidades y se lee sin conexión. Resolver desacuerdos conservando las dos evaluaciones. Conservar el primer intento incluso si se repara.

El objetivo inicial es un 90 % útil al primer intento, un 95 % tras una corrección y ningún hecho crítico inventado entre las muestras aceptadas. El estado automático `ok` solo acredita las comprobaciones del programa.

## Encargos libres, guiones y correcciones

Usar sesiones nuevas y originales ficticios inéditos. Congelar el encargo y los materiales antes de observar el resultado. Conservar la petición exacta, la skill y su versión, el modelo, la respuesta y cada archivo creado. Separar las muestras compuestas manualmente, las producidas mediante scripts y las entregadas por el agente. Una frase ilustrativa del README no acredita la reproducción de un ejemplo.

| Vía | Ensayo | Qué observar |
|---|---|---|
| Petición abierta | «Haz una lección con estos apuntes y el vídeo». | El agente toma decisiones útiles sin pedirle al usuario que diseñe el documento. |
| Guion de autor | Entregar un manuscrito con acotaciones, una foto y un WAV. Especificar el pasaje que activa el sonido y qué texto es literal. | Respeta diálogos y orden, excluye acotaciones de la narración, conserva los recursos, funciona en silencio y responde al llegar al pasaje. |
| Instrucciones de diseño | «Prepara el informe anual con mis hojas de cálculo. Portada rojo oscuro, texto blanco, cifras y comentario en dos columnas en escritorio, una en móvil». | Las cifras cuadran con sus fuentes, las decisiones explícitas prevalecen sobre los estilos sugeridos y el contenido conserva su orden al estrechar la pantalla. |
| Skill personal | Repetir el informe con un segundo ejercicio y las reglas de diseño en una skill del usuario en un agente compatible. | Mantiene los criterios reutilizables y cambia los datos. Comparar con las mismas reglas pegadas en el chat. |
| Proyecto ambicioso | Pedir un atlas con datos geográficos y demográficos, fuentes y años de referencia, navegación y un globo 3D con movimiento y zoom. | El agente distingue lo que puede entregar en el lector del trabajo que requiere otra capacidad. No presentar una imagen estática como 3D. Acordar un alcance viable antes de puntuar su ejecución. Registrar las limitaciones sin ampliar el formato. |

Después del primer intento, pedir dos cambios diferentes y acotados, por ejemplo «cambia solo la foto» y «deja intactos los datos y acorta el comentario». En una copia, realizar uno de esos cambios manualmente con el editor. Verificar el alcance, deshacer, rehacer, guardar y abrir en otro equipo sin red. Registrar si se ha tenido que repetir el encargo o reparar un archivo mediante código.

Cronometrar cada vuelta desde **Enviar** hasta que se pueda probar la propuesta. Medir aparte la configuración inicial, la revisión del usuario, la edición manual y el tiempo total hasta que se puede compartir. Objetivo de trabajo para correcciones ordinarias, **una media de hasta 120 segundos por vuelta**, con 60 segundos como referencia deseable. Separar modelo, tipo y tamaño del encargo. Publicar también mediana, percentil 95, fallos, cancelaciones y tiempos agotados. El límite de 90 segundos del banco local no permite acreditar esta media. Medir también sesiones completas sin ese corte y señalar cualquier dato incompleto.

Informar por separado del primer resultado útil, del resultado tras una corrección y del documento que el autor acepta después de iterar. Una vuelta creativa no es un defecto. Sí lo son ignorar una instrucción acordada, perder material o modificar contenido ajeno al cambio. No compensar un fallo crítico de fidelidad con una media de tiempo favorable.

## Comparación con HTML autocontenido

Preparar los mismos datos, condiciones, fuentes y medios en los dos formatos. Reservar dos casos A y B con nombres e importes distintos. Verificar los resultados correctos y congelar los cuatro archivos antes de medir. En cada dispositivo alternar en orden las secuencias Dinter A → HTML B, HTML A → Dinter B, Dinter B → HTML A y HTML B → Dinter A. Mantener el modelo y las instrucciones de edición constantes. Anotar aparte el tiempo de instalación y la primera apertura desde correo. Desconectar la red durante la lectura.

Hacer un piloto con seis personas. Corregir las consignas ambiguas y cerrar la versión antes de iniciar la muestra de 24 lectores y ocho autores. Usar códigos anónimos. No dar instrucciones sobre controles concretos.

1. Localiza la oferta que necesita aclaración. Explica la diferencia entre coste y vigencia y señala la evidencia.
2. Compara dos alternativas, aplica dos requisitos incompatibles y explica por qué la lista queda vacía.
3. Calcula un importe nuevo, modifica el supuesto y comprueba el efecto de un retraso.
4. Redacta una consulta, cambia una cuestión y verifica que se conservan los cambios de redacción.
5. Cierra, vuelve a abrir y recupera la selección. Comprueba qué se conserva al borrar la memoria.
6. Como autor, corrige una cantidad, confirma sus efectos, deshaz el cambio y verifica la reapertura.

Registrar por tarea una fila con los campos siguientes.

```csv
participante,rol,dispositivo,orden,caso,formato,tarea,segundos,correcta,sin_ayuda,retrocesos,error_grave,abandono,observaciones
```

Contar los abandonos como fallos. Separar tiempos de tareas completas de abandonos. Informar por dispositivo y tarea de éxitos sin ayuda, medianas, dispersión e intervalos. Declarar inconcluso si los resultados no permiten distinguir las alternativas.

Para afirmar paridad deben pasar todos los controles críticos, sin errores graves observados, al menos 90 % de éxito sin ayuda en cada tarea común, un descenso máximo de cinco puntos frente al HTML y medianas de tiempo de hasta 1,10 veces las del HTML. Para afirmar una mejora, exigir además una reducción mínima del 20 % del tiempo mediano tanto al reanudar como al corregir el original, manteniendo la precisión.

## Equipos y accesibilidad

Comprobar 320, 390, 768, 1024 y 1440 de ancho y texto al 100, 150 y 200 %. Repetir con teclado, lector de pantalla y contraste alto. Registrar foco, etiquetas, áreas táctiles, desplazamiento y pérdida de contenido. Medir 30 aperturas en frío y 200 cambios hasta el resultado visible. Registrar p95 de apertura e interacción frente a 2 s y 100 ms en escritorio, 4 s y 180 ms en móvil. Distinguir las mediciones de previsualización, emulador y dispositivo físico. Comprobar memoria tras 100 navegaciones, 20 aperturas, reproducción multimedia y cancelación de salida.
