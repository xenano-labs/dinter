# Especificación del formato Dinter

Un documento `.dint` combina contenido, datos y controles declarativos. Los visores abren el documento en modo de solo lectura y separan el estado del lector del archivo original.

## Fuentes locales, color del texto y validación

El estilo `fontFamily` admite una familia local o varias por orden de preferencia, separadas por comas, como `Georgia, serif`. La lista completa admite hasta 100 unidades UTF-16. Cada nombre debe contener algún carácter distinto del espacio. Se admiten letras y dígitos decimales del plano multilingüe básico de Unicode, espacios ASCII, guiones y guiones bajos. Escribe nombres simples sin comillas, rutas ni URL. El lector utiliza las fuentes locales y las sustituciones de cada plataforma. Nunca descarga fuentes. El esquema comprueba la estructura de la lista. Los SDK y lectores también validan las categorías de caracteres Unicode y cuentan las unidades UTF-16.

El color de texto de la página se aplica a su título y a los párrafos sin color propio. Si un contenedor más próximo define otro color, se hereda ese color. El estilo explícito, la variante y el tema de texto tienen prioridad sobre la herencia. Las preferencias de contraste del lector prevalecen sin modificar el archivo.

El esquema JSON comprueba la estructura y el número de argumentos de los operadores. Valida también el paquete con un SDK o la CLI. Las referencias, la correspondencia de los fragmentos de texto, las selecciones, los intervalos, los tipos de cálculo, las unidades, los límites de operaciones y la huella del PDF dependen del contenido y de sus recursos.

## Extensiones de interacción v3

Estas funciones requieren Dinter 3.1 o posterior. El SDK 0.4.0 admite sus declaraciones.

- Un fragmento de texto en `spans` admite una `note` opcional de texto plano local (1 a 2000 unidades UTF-16, con contenido visible), incompatible con `url` y `page`. Al activarlo se consulta la nota sin navegar. La concatenación de los fragmentos sigue reproduciendo `text`.
- En un enlace de audio con `sound`, `soundAt` puede indicar el identificador de un bloque de texto directo de la misma página. El efecto espera a que el pasaje aparezca en la zona de lectura. Los bucles con ancla se relevan en orden de documento. Los efectos puntuales ya recorridos no se acumulan al activar el sonido. No presupongas una velocidad de lectura ni sincronía exacta.
- La expresión booleana `["visited","archivo"]` se refiere al identificador de una página existente. Comienza en falso y pasa a verdadero al entrar en esa página, antes de resolver los bloques. Una visita repetida es idempotente. El lector conserva las visitas en la sesión. Solo se guardan entre sesiones al recordar respuestas. Los marcadores no incluyen el historial.
- En `live.bindings`, `sound` admite `once` y `loop` para un máximo de cuatro bloques `audio` hijos directos de cada página. Cada uno requiere un identificador, un recurso WAV local y la transcripción habitual. Un audio sin `sound` mantiene reproducción manual.
- Los sonidos empiezan desactivados. Con el altavoz activo, un efecto se inicia al entrar en la página o cuando su condición `when` pasa a verdadera. Sin condición, se inicia al entrar o activar el altavoz. `once` suena una vez por activación y `loop` se repite. Al ocultarse el bloque, salir de la página o silenciar el documento, se detiene. Volver a dibujar el mismo estado no lo reinicia. La autorización del lector no se guarda en el archivo.
- Para ensayar un recorrido sin reproducir audio, usa `dinter evaluate obra.dint --visit=inicio --visit=archivo --visit=inicio`. El campo `visible` enumera los identificadores de bloques directos visibles en la última página. Tras `--`, cada argumento asigna un valor a un campo. Usa `-- --visit=valor` para un campo llamado `--visit`.

## Modelo interactivo v3

La versión 3 del manifiesto conserva el contenedor binario. El lector comprueba `version` antes de abrir. Las versiones 1 y 2 rechazan `live`. Los lectores antiguos pueden rechazar un archivo v3. No existe conversión automática a v1 de un documento con reglas.

El objeto opcional `live` contiene mapas de reglas, conjuntos y enlaces. El motor local de Core resuelve el contrato semántico. El esquema JSON del SDK cubre la estructura.

- `rules` asigna a un identificador una fórmula con `expr` y, de forma opcional, `unit` y `source`.
- `datasets` usa el ID de un conjunto existente. `key` identifica una columna de texto única y no vacía. `columns` asigna fórmulas a campos declarados que deben faltar en todas las filas originales.
- `bindings` usa el ID del bloque. En un texto sencillo enlazado, cada `{{regla}}` del título o cuerpo inserta su resultado. `when` exige una regla booleana, `progress` una numérica. `export` con valor `text` permite guardar el texto resultante por decisión del lector.
- Una tabla acepta `where` como expresión booleana por fila y `differences` como regla booleana que oculta coincidencias entre filas visibles seleccionadas. En un gráfico, `view` hereda las filas visibles de una tabla del mismo conjunto. `startField` admite una columna numérica de la misma unidad para representar intervalos.
- Para contar unidades indivisibles, un control `range` admite `step` en su enlace. El paso es entero positivo de 32 bits. Los extremos son enteros entre −10¹² y 10¹², con un máximo de 10.000 intervalos. Tanto el máximo como el valor inicial deben ser alcanzables desde el mínimo con pasos completos.
- Un selector con una única opción de valor nulo puede enlazar `optionsFrom` al identificador de una tabla que lo usa en un único filtro. Las opciones se obtienen de la columna de origen en orden de aparición, sin nulos, textos en blanco ni repetidos. El límite es de 2.048 valores. Las columnas calculadas quedan excluidas.
- `variant` admite `hero`, `accent`, `card`, `warning` y `caption`. El estilo local tiene prioridad. `artwork` decora textos con hasta 64 polígonos, cada uno con un color hexadecimal `fill` y una lista `points` de 3 a 128 pares de coordenadas normalizadas entre 0 y 1.
- `dinter review archivo.dint` devuelve avisos JSON de referencias sin uso, fuentes y contraste. El autor juzga los avisos. Un paquete inválido produce un error.
- `dinter index-pdf origen.dint indexado.dint` añade `live.evidence` a partir de un PDF de confianza. Contiene su SHA-256 hexadecimal y `pages`, de 1 a 512 textos inertes de página (65 536 caracteres por página y un millón en conjunto). Un enlace de texto, gráfico o progreso admite `"cite":{"page":1,"quote":"Ejemplo"}`. La cita de hasta 2 000 caracteres debe coincidir con el texto indexado de esa página tras normalizar espacios, respetando mayúsculas. Se rechazan la página cero, citas inexistentes y discrepancias de huella. Conviene cotejar la extracción con el original antes de publicar. La huella identifica los bytes del PDF, pero no garantiza una transcripción fiel. El lector muestra el texto sin conexión. Las páginas escaneadas requieren transcripción aparte.
- `sourcePdf` identifica un PDF opcional en `recursos/` sujeto a los límites del paquete. Se conserva como bytes para extracción voluntaria. La comprobación de cabecera y final de archivo no garantiza que el PDF de origen sea seguro. El lector no lo ejecuta ni lo abre automáticamente.

### Expresiones

Un literal es una cadena, un booleano o un número decimal. Una operación es una matriz cuyo primer elemento es el nombre de la operación. Por ejemplo, `["round",["mul",["input","coste"],["percent",20]],2]` calcula un 20 % redondeado a dos decimales. Los empates se redondean alejándose de cero.

| Forma | Semántica |
| --- | --- |
| `input id`, `rule id` | Valor del control o de una regla. En la CLI, los selectores reciben un índice desde cero. |
| `cell conjunto clave campo`, `row campo` | Dato original por clave o campo de la fila. En los filtros se admiten columnas calculadas. |
| `aggregate operación tabla campo` | sum, count, min, max o average de la vista. count con asterisco cuenta filas. Los demás omiten ausencias. Una columna o filtro no puede depender de un agregado. |
| `add sub mul div min max round` | Dos operandos numéricos. round admite de 0 a 28 decimales. abs y percent son unarios. |
| `eq lt le gt ge and or not if` | Comparación de operandos del mismo tipo, lógica y elección condicional. if solo evalúa la rama elegida. |
| `date days concat` | Fecha civil AAAA-MM-DD o DD/MM/AAAA, primera fecha menos segunda en días y concatenación de textos. |
| `missing estado` | unknown, excluded, unquoted o na. Las operaciones propagan la ausencia. En las columnas calculadas falta la celda. Mantener el motivo en otra columna cuando importe. |

Se rechazan referencias inexistentes, ciclos, unidades declaradas incompatibles en sumas y comparaciones, y expresiones que superen 32 niveles, 10.000 nodos o el presupuesto estático de un millón de operaciones. La aritmética utiliza decimal de .NET. Las cantidades no convierten divisas. En las entradas numéricas se acepta punto o coma decimal sin agrupación de miles.

El lector asocia la última página, el desplazamiento, la escala y las pestañas a una huella del documento y sus recursos. Con autorización, el estado local también incluye opciones, fechas, cantidades, casillas y filas elegidas. Se guarda como JSON local sin cifrado adicional. El texto libre permanece en la sesión salvo autorización específica para cifrar las notas con la protección local de Windows o Android. La exportación de campos excluye las notas. Los marcadores JSON solo contienen versión, huella y página. El original permanece intacto.

La exportación voluntaria `dinter-answers` versión 1 incluye una matriz `fields`. Cada elemento contiene `id`, `label`, `kind`, `value` y la unidad declarada, si existe. El lector elige las respuestas válidas o columnas de filas seleccionadas visibles en la página activa. Los índices `row` parten de cero y corresponden al orden original. La vista previa muestra el contenido antes de guardar. La salida de texto incluye los valores resueltos, por lo que también debe revisarse antes de compartir.

Prueba reproducible con `dinter evaluate Decision-es.dint n=40 days=3`. Las dos rutas visibles cuestan 90 y 110 euros.

## Comportamiento

### Campos de entrada

Un bloque `input` requiere `id`, `title` e `inputKind`. Los tipos disponibles son `text`, `multiline`, `number`, `date`, `time`, `email`, `tel`, `url`, `color`, `checkbox`, `switch` y `range`. Usa un bloque `selector` para una lista de opciones predefinidas. La fecha, la hora y el color se introducen mediante campos de texto. Android muestra un teclado adaptado al tipo cuando está disponible.

- Usa `placeholder` para una indicación, `text` para ayuda visible y `clearable: true` para añadir una acción de borrado a un campo de escritura. Usa `initial` para un valor inicial de texto. Usa `"true"` o `"false"` para una casilla o interruptor y un decimal con punto para los números. Un deslizador requiere `minimum` y `maximum` y empieza en el mínimo si se omite su valor inicial. Una casilla o interruptor empieza desactivado.
- Usa `style` con `foreground`, `background`, `borderColor`, `borderWidth`, `radius`, `padding` y `margin`. Puedes añadir un icono PNG o JPEG en `recursos/` mediante `resource`.
- Un filtro de tabla puede usar el ID del campo en `filters[].selector`. El tipo del campo debe coincidir con el dato de la tabla. El filtro utiliza coincidencia exacta y omite los campos de texto o número vacíos. Los valores se mantienen al navegar durante la sesión y el archivo publicado sigue siendo de solo lectura.

Estos bloques requieren un visor que admita `input`. [Ejemplo en español](../Examples/inputs/manifest.es.json) · [Ejemplo en inglés](../Examples/inputs/manifest.en.json)

### Contenedor

La extensión .dint tiene una firma propia y almacena los recursos y el directorio en flujos Brotli independientes (RFC 7932). Todos los enteros se escriben en orden de bytes de menor a mayor (little-endian). La revisión del contenedor es independiente de la versión del modelo documental.

| Desplazamiento en bytes | Tamaño | Valor |
|---|---:|---|
| 0 | 8 | Firma `44 49 4E 54 0D 0A 1A 0A` |
| 8 | 1 | Revisión del contenedor `1` |
| 9 | 8 | Desplazamiento absoluto del directorio comprimido |
| 17 | 4 | Tamaño del directorio descomprimido en bytes |
| 21 | Variable | Flujos Brotli consecutivos de los recursos, en el orden del directorio |
| Desplazamiento del directorio | Hasta el final del archivo | Un flujo Brotli que contiene el directorio |

El directorio descomprimido empieza con un número de entradas de cuatro bytes. Cada registro contiene un tamaño de nombre de dos bytes, los bytes del nombre UTF-8 estricto sin terminador, un tamaño descomprimido de cuatro bytes y uno comprimido de cuatro bytes. Los nombres son únicos y distinguen mayúsculas. Cada flujo Brotli debe consumir y producir exactamente las cantidades declaradas. Los flujos de recursos terminan donde empieza el directorio. El directorio decodificado carece de bytes sobrantes.

Los límites generales son 256 MiB en disco, 8 MiB para el directorio decodificado y de 1 a 65.535 entradas y bytes por nombre. Un flujo comprimido puede superar su tamaño descomprimido en hasta 65.536 bytes. Cada modelo aplica sus propios límites y admite solo las entradas previstas. El lector debe rechazar revisiones desconocidas, nombres duplicados y tamaños incoherentes, y tratar los nombres como identificadores lógicos del documento.

El contenedor no proporciona confidencialidad.


Un .dint usa el contenedor binario descrito a continuación, con un único `manifest.json` UTF-8 sin BOM en la raíz y, cuando se usan imágenes, las entradas referenciadas dentro de `recursos/`. Las rutas distinguen mayúsculas y minúsculas, usan barras `/` y rechazan segmentos vacíos, `.` y `..`. El paquete se interpreta en memoria. Se admiten hasta 64 MiB comprimidos y descomprimidos en total, con un máximo de 4 MiB para el manifiesto y 24 MiB por recurso. Las imágenes PNG y JPEG admiten hasta 16.000 píxeles por lado y 48 millones de píxeles en total.

El manifiesto declara `format: "interactive-document"` y `version: 1`. Requiere un título y al menos una página. Cada página contiene un identificador, un título y bloques en orden de lectura. Los identificadores admiten letras ASCII, números, guion y guion bajo. Los identificadores de página son únicos. Los identificadores de bloque que se declaren son únicos en todo el documento. Se rechazan las versiones o tipos de bloque desconocidos, las propiedades sin definir y los nombres JSON duplicados.

### Audio integrado

Un bloque de tipo audio contiene un título, una transcripción en text y una ruta resource bajo recursos/. El recurso es un WAV PCM estándar con cabecera de 44 bytes, muestras de 16 bits, uno o dos canales y frecuencia de 8 a 48 kHz. La grabación se incluye en el .dint y se reproduce sin conexión en un lector compatible cuando la persona pulsa el control.

### Datos

`data` es un mapa de conjuntos de datos. Cada conjunto declara `fields` y `rows`. Los campos tienen `id`, `label` y `type` (`text`, `number` o `boolean`), y pueden declarar `unit`. Una fila asigna valores a los identificadores de campo. Un valor omitido o `null` es un dato ausente. Los números deben poder representarse como decimales .NET. El visor presenta los números con el formato regional español.

### Bloques

| Tipo | Atributos | Comportamiento |
|---|---|---|
| `text` | `text`, `title` y `spans` opcionales | Texto con saltos de línea. Los fragmentos admiten negrita, cursiva, código y resaltado. |
| `section` | `title`, `blocks` | Sección plegada inicialmente. Puede contener otros bloques. |
| `group` | `blocks` | Contenedor visible de bloques, útil para trasladar el aspecto de cabeceras, paneles y secciones HTML. |
| `tabs` | `blocks`, `default` opcional | Pestañas nativas. Cada bloque hijo es un grupo con título. El índice inicial empieza en cero. |
| `progress` | `title`, `minimum`, `maximum`, `value` opcional | Indicador nativo. Si falta el valor, muestra progreso indeterminado. |
| `selector` | `id`, `title`, `options`, `default` opcional | Opciones con `label` y `value`. La opción inicial usa índice cero salvo que se indique otro. |
| `table` | `id`, `title`, `dataset`, `columns`, `filters`, `details`, `sort`, `compare`, `search` | Se pueden ordenar las columnas, seleccionar filas y buscar dentro de la tabla activando las opciones correspondientes. La búsqueda también actualiza sus indicadores. |
| `metric` | `title`, `table`, `operation`, `field` | Recalcula `count`, `sum`, `min`, `max` o `average`. Salvo `count`, requiere un campo numérico. |
| `image` | `resource`, `text` | Imagen local y descripción visible. |
| `video` | `title`, `url` o `resource`, `text` y `offlineBytes` opcionales | `url` enlaza a un MP4 por HTTPS. En v2, `resource` incrusta un MP4 local para reproducirlo sin conexión. |
| `link` | `title`, `page` o `url` | Navega a una página o abre una URL HTTP(S) sin credenciales en el navegador habitual al pulsar. |

Cada filtro liga `field` a un `selector`. Varios filtros se combinan con Y. Un selector con valor `null` desactiva su filtro. Las comparaciones de texto del filtro se hacen sobre el valor exacto. Los indicadores calculan sobre todas las filas que coinciden, aunque la tabla esté paginada. Se omiten los valores numéricos ausentes. Si no queda ningún valor, el indicador muestra un guion. El detalle muestra los campos listados en `details`, o todos los campos si se omite. La selección de filas para comparar se conserva al cambiar los filtros. La búsqueda incluye texto y datos de todas las páginas e ignora mayúsculas y tildes.

### Presentación nativa v2

El manifiesto mantiene `format: "interactive-document"` y usa `version: 2`. Sigue usando la revisión existente del contenedor y las mismas reglas de recursos. Dinter 2.2 abre directamente los documentos v1 y los `.dinter` heredados. Una edición de v1 conserva esa versión hasta que se aplica una función exclusiva de v2.

- `theme.page`, `theme.text` y `theme.group` son estilos predeterminados para las páginas, los bloques de texto y los grupos. El estilo local tiene prioridad propiedad a propiedad. Con `style.layout` se fija el máximo de columnas, el ancho mínimo, la separación y el orden. Las columnas se ajustan al espacio disponible.
- Un bloque de texto puede estar vacío. Cuando contiene `spans`, concatenar sus fragmentos no vacíos debe reproducir exactamente `text`, incluidos los saltos de línea. Cada fragmento admite negrita, cursiva, código y resaltado, además de un destino opcional. `page` apunta a una página existente y `url` usa HTTP o HTTPS absoluto sin credenciales.
- Un bloque `chart` exige título, un `dataset` existente y un objeto `chart`. `category` debe identificar un campo `text` y `value` un campo `number`. La etiqueta del valor incluye la `unit` que tenga el campo. Los campos `boolean` siguen disponibles en tablas y filtros. Una medida ausente o nula se muestra como un guion largo y una categoría ausente usa el número de fila.
- El gráfico de barras usa una escala común que incluye el cero y dispone los valores negativos a su izquierda. `limit` admite de 1 a 60 filas y vale 12 por defecto. El visor indica cuántas quedan fuera. `positiveColor` y `negativeColor` admiten `#RRGGBB`. El gráfico respeta el orden del conjunto de datos y muestra un estado vacío. Los filtros de tabla actúan sobre la tabla y los indicadores asociados.

`dinter exportar-v1 origen.dint compatible.dint` escribe un archivo nuevo si la conversión conserva todo el contenido. Si hay un tema, un gráfico, un enlace dentro del texto o un bloque de texto vacío, el comando identifica los elementos incompatibles y rechaza la exportación.

### Publicación

Las páginas y bloques admiten un objeto opcional `style` con valores nativos. Los colores usan `#RRGGBB`; las medidas usan píxeles lógicos y los márgenes y rellenos se declaran como cuatro valores en orden superior, derecho, inferior e izquierdo. `hideTitle` permite que una página use como título visible una cabecera que forma parte de sus bloques.

El importador aplica CSS del HTML y de hojas locales. Traduce colores, fondos, tipografía, márgenes, rellenos, bordes y anchuras compatibles. También convierte distribuciones frecuentes de Grid y Flexbox a filas y columnas adaptables. `style.layout` declara el tope de columnas, su ancho mínimo, la separación y el orden visual. Las columnas pueden reducirse al estrechar la ventana. Las reglas de posicionamiento avanzado, las hojas remotas y las animaciones CSS requieren un equivalente adicional.

El visor traduce `<details open>`, `<progress>`, `<meter>` y las pestañas estructuradas con `role="tablist"` y relaciones `aria-controls`. El HTML puede conservar énfasis, código y resaltado mediante fragmentos de texto. Las pestañas funcionan por clic y teclado mediante el control nativo.

Las tablas importadas admiten búsqueda. Dentro de una sección con una sola tabla, un `select` de un formulario cuyo atributo `name` coincide con el encabezado de una columna de texto se puede convertir en un filtro. Un `output` con `data-dinter-count` crea un recuento y `data-dinter-sum="Nombre de columna"` crea la suma de una columna numérica. El importador reconoce columnas enteramente numéricas o con una unidad común y conserva como texto los códigos con ceros iniciales. Los controles se calculan localmente con la lógica del visor.

El bloque `video` guarda la URL. Al pulsar Reproducir, el visor descarga un MP4 temporal de hasta 128 MiB por HTTPS y lo entrega al reproductor nativo de Windows. La descarga necesita conexión. El archivo temporal se elimina al dejar el panel de vídeo. Para generarlo desde HTML, el importador busca una fuente MP4 por HTTPS en `<video src>` o `<source src>`.

Para YouTube, usa la URL de Compartir en un bloque `link`. Los visores con reproductor oficial lo abren a petición del usuario. Los demás visores pueden seguir el enlace. Para un MP4 que tengas permiso de distribuir, `offlineBytes` indica el tamaño exacto en bytes (hasta 128 MiB). El lector muestra el tamaño antes de guardar una copia local. Si el lector no reconoce `offlineBytes`, usa un manifiesto que omita ese campo.

Los lectores que admiten MP4 incrustado abren un `video` v2 con `resource` bajo `recursos/`. El archivo viaja dentro del documento. Se mantienen los límites de 24 MiB por recurso y 64 MiB en total. El bloque omite `url` y `offlineBytes`. La exportación a v1 indica esta incompatibilidad.

`manifest.schema.json` describe la estructura para herramientas de autoría. El comando de validación verifica además los identificadores únicos, las referencias entre elementos, los tipos de los datos y las entradas reales del paquete.

```powershell
.\herramientas\dinter.exe empaquetar .\manifest.json .\mi-documento.dint
.\herramientas\dinter.exe validar .\mi-documento.dint
.\herramientas\dinter.exe inspeccionar .\mi-documento.dint --json
```

La primera operación crea una publicación nueva. Si el destino existe, debe elegirse otra ruta. La inspección entrega el manifiesto original como JSON y un inventario de recursos. Los comandos devuelven 0 si terminan correctamente, 1 si falla la lectura o validación y 2 ante argumentos incorrectos.

Una instrucción para un asistente con herramientas puede ser «Devuélveme un .dint versión 1 conforme a la especificación y al esquema adjuntos. Crea el manifiesto y sus recursos, empaqueta el archivo con dinter, valídalo y entrégalo». Se incluyen dos ejemplos completos que se pueden volver a empaquetar.
