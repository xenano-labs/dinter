# Evaluación de uso de Dinter 3

Separar los fallos técnicos, la corrección del contenido y la utilidad para el lector. Registrar versión, plataforma, lector, modelo, estado de conexión y huella de cada muestra. Usar material ficticio, sin datos de clientes.

## Prueba de autoría

Ejecutar el [banco local](README.md) con tres repeticiones por encargo. Asignar identificadores aleatorios a los archivos antes de entregar a dos revisores independientes el encargo, los adjuntos y el resultado. Para cada resultado, ambos anotan por separado los hechos ausentes o inventados, la utilidad de la interacción, la legibilidad y el tiempo para corregirlo. Un resultado útil permite resolver la tarea solicitada, respeta hechos y unidades y se lee sin conexión. Resolver desacuerdos conservando las dos evaluaciones. Conservar el primer intento incluso si se repara.

El objetivo inicial es un 90 % útil al primer intento, un 95 % tras una corrección y ningún hecho crítico inventado entre las muestras aceptadas. El estado automático `ok` solo acredita las comprobaciones del programa.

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
