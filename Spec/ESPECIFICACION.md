---
timestamp: 2026-12-04
---
# Documentos interactivos .dint, versión 1

## Problema y por qué

Un documento empresarial extenso necesita conservar una versión publicable y permitir que cada destinatario encuentre, filtre y compare la información por su cuenta. Una colección de vistas estáticas obliga al autor a anticipar cada consulta.

## Objetivos

Definir un formato público y versionado, distribuible como un archivo, con un visor nativo de Windows que permita explorar el contenido sin conexión y una herramienta para crear, validar e inspeccionar documentos.

## Fuera de alcance

Edición en el visor, persistencia de ajustes del lector, comprobación criptográfica de autoría y ejecución de scripts o lenguajes de propósito general.

## Usuarios y contexto

El autor prepara datos y estructura de lectura. El destinatario instala el visor una vez y abre archivos independientes. Un generador, incluido un asistente capaz de crear archivos y ejecutar herramientas, puede publicar con el mismo contrato.

## Qué podrá hacer el usuario

Navegar por páginas, buscar en títulos y datos, abrir secciones, usar desplegables, ordenar tablas, leer una fila, seleccionar filas y compararlas. Los indicadores se actualizan cuando cambia el conjunto filtrado. Puede consultar imágenes incluidas y abrir enlaces externos por acción expresa.

## Qué resultado obtiene

El creador obtiene un archivo .dint listo para copiar. El destinatario ve una publicación en cuyo interior puede consultar los datos y obtener resultados derivados de los filtros de su sesión.

## Qué debe respetar

La lógica de interacción reside en el visor. El paquete guarda contenido, datos y declaraciones de controles. El visor abre los bytes en modo de lectura y mantiene la selección en memoria. La modificación externa del archivo es posible y el formato carece de firma.

## Comportamiento

### Campos de entrada

Un bloque `input` requiere `id`, `title` e `inputKind`. Los tipos disponibles son `text`, `multiline`, `number`, `date`, `time`, `email`, `tel`, `url`, `color`, `checkbox`, `switch` y `range`. Usa un bloque `selector` para una lista de opciones predefinidas. La fecha, la hora y el color se introducen mediante campos de texto. Android muestra un teclado adaptado al tipo cuando está disponible.

- Usa `placeholder` para una indicación, `text` para ayuda visible y `clearable: true` para añadir una acción de borrado a un campo de escritura. Usa `initial` para un valor inicial de texto. Usa `"true"` o `"false"` para una casilla o interruptor y un decimal con punto para los números. Un deslizador requiere `minimum` y `maximum` y empieza en el mínimo si se omite su valor inicial. Una casilla o interruptor empieza desactivado.
- Usa `style` con `foreground`, `background`, `borderColor`, `borderWidth`, `radius`, `padding` y `margin`. Puedes añadir un icono PNG o JPEG en `recursos/` mediante `resource`.
- Un filtro de tabla puede usar el ID del campo en `filters[].selector`. El tipo del campo debe coincidir con el dato de la tabla. El filtro utiliza coincidencia exacta y omite los campos de texto o número vacíos. Los valores se mantienen al navegar durante la sesión y el archivo publicado sigue siendo de solo lectura.

Estos bloques requieren un visor que admita `input`. [Ejemplo en español](../Examples/inputs/manifest.es.json) · [Ejemplo en inglés](../Examples/inputs/manifest.en.json)

### Contenedor

La extensión .dint tiene una firma propia y almacena los recursos y el directorio en flujos Brotli independientes (RFC 7932). El mismo contenedor sirve para documentos interactivos y de página fija. Todos los enteros se escriben en orden de bytes de menor a mayor (little-endian). La revisión del contenedor es independiente de la versión del modelo documental.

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

Para convertir un documento ya creado usa `dinter repack origen.dint destino.dint`. El contenedor nuevo se abre sin contraseña y no proporciona confidencialidad. Cualquier implementación compatible puede leerlo. El [empaquetador de páginas fijas](../Faithful/pack_fixed.py) en Python usa los paquetes `PyMuPDF` y `Brotli`.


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
| `video` | `title`, `url`, `text` y `offlineBytes` opcionales | `url` es un enlace HTTPS absoluto directo a un MP4, sin credenciales. |
| `link` | `title`, `page` o `url` | Navega a una página o abre una URL HTTP(S) sin credenciales en el navegador habitual al pulsar. |

Cada filtro liga `field` a un `selector`. Varios filtros se combinan con Y. Un selector con valor `null` desactiva su filtro. Las comparaciones de texto del filtro se hacen sobre el valor exacto. Los indicadores calculan sobre todas las filas que coinciden, aunque la tabla esté paginada. Se omiten los valores numéricos ausentes. Si no queda ningún valor, el indicador muestra un guion. El detalle muestra los campos listados en `details`, o todos los campos si se omite. La selección de filas para comparar se conserva al cambiar los filtros. La búsqueda incluye texto y datos de todas las páginas e ignora mayúsculas y tildes.

### Publicación

Las páginas y bloques admiten un objeto opcional `style` con valores nativos. Los colores usan `#RRGGBB`; las medidas usan píxeles lógicos y los márgenes y rellenos se declaran como cuatro valores en orden superior, derecho, inferior e izquierdo. `hideTitle` permite que una página use como título visible una cabecera que forma parte de sus bloques.

El importador aplica CSS del HTML y de hojas locales. Traduce colores, fondos, tipografía, márgenes, rellenos, bordes y anchuras compatibles. También convierte distribuciones frecuentes de Grid y Flexbox a filas y columnas adaptables. `style.layout` declara el tope de columnas, su ancho mínimo, la separación y el orden visual. Las columnas pueden reducirse al estrechar la ventana. Las reglas de posicionamiento avanzado, las hojas remotas y las animaciones CSS requieren un equivalente adicional.

El visor traduce `<details open>`, `<progress>`, `<meter>` y las pestañas estructuradas con `role="tablist"` y relaciones `aria-controls`. El HTML puede conservar énfasis, código y resaltado mediante fragmentos de texto. Las pestañas funcionan por clic y teclado mediante el control nativo.

Las tablas importadas admiten búsqueda. Dentro de una sección con una sola tabla, un `select` de un formulario cuyo atributo `name` coincide con el encabezado de una columna de texto se puede convertir en un filtro. Un `output` con `data-dinter-count` crea un recuento y `data-dinter-sum="Nombre de columna"` crea la suma de una columna numérica. El importador reconoce columnas enteramente numéricas o con una unidad común y conserva como texto los códigos con ceros iniciales. Los controles se calculan localmente con la lógica del visor.

El bloque `video` guarda la URL. Al pulsar Reproducir, el visor descarga un MP4 temporal de hasta 128 MiB por HTTPS y lo entrega al reproductor nativo de Windows. La descarga necesita conexión. El archivo temporal se elimina al dejar el panel de vídeo. Para generarlo desde HTML, el importador busca una fuente MP4 por HTTPS en `<video src>` o `<source src>`.

Para YouTube, usa la URL de Compartir en un bloque `link`. Los visores con reproductor oficial lo abren a petición del usuario. Los demás visores pueden seguir el enlace. Para un MP4 que tengas permiso de distribuir, `offlineBytes` indica el tamaño exacto en bytes (hasta 128 MiB). El lector muestra el tamaño antes de guardar una copia local. Si el lector no reconoce `offlineBytes`, usa un manifiesto que omita ese campo.

`manifest.schema.json` describe la estructura para herramientas de autoría. El comando de validación verifica además los identificadores únicos, las referencias entre elementos, los tipos de los datos y las entradas reales del paquete.

```powershell
.\herramientas\dinter.exe empaquetar .\manifest.json .\mi-documento.dint
.\herramientas\dinter.exe validar .\mi-documento.dint
.\herramientas\dinter.exe inspeccionar .\mi-documento.dint --json
```

La primera operación crea una publicación nueva. Si el destino existe, debe elegirse otra ruta. La inspección entrega el manifiesto original como JSON y un inventario de recursos. Los comandos devuelven 0 si terminan correctamente, 1 si falla la lectura o validación y 2 ante argumentos incorrectos.

Una instrucción para un asistente con herramientas puede ser «Devuélveme un .dint versión 1 conforme a la especificación y al esquema adjuntos. Crea el manifiesto y sus recursos, empaqueta el archivo con dinter, valídalo y entrégalo». Se incluyen dos ejemplos completos que se pueden volver a empaquetar.

## Criterios de aceptación

- Los dos ejemplos se validan y se abren con el mismo instalable de Windows x64.
- Cambiar un filtro actualiza la tabla y los indicadores. Orden, búsqueda, comparación, detalle y enlaces internos funcionan en el visor.
- Las imágenes incluidas se muestran desde los bytes del archivo. Un paquete inválido produce un error de lectura legible.
- La suma SHA-256 de cada publicación es idéntica antes y después de las interacciones.
- Una instalación por usuario ofrece apertura de .dint y desinstalación mediante Aplicaciones instaladas.

## Cómo lo demuestra

La prueba del ejecutable usa sus controles WPF, registra los resultados y captura las vistas renderizadas. La herramienta de publicación valida los ejemplos y rechaza paquetes inválidos con código de salida distinto de cero.

## Coste de no construirlo

Los destinatarios seguirían recibiendo un informe estático y necesitarían archivos adicionales o una aplicación de edición para consultar otras vistas.

## La alternativa más barata

Una hoja de cálculo ya permite filtrar y recalcular, y es útil cuando los destinatarios aceptan sus controles y flujo de trabajo de edición. Un visor dedicado aporta navegación y gestión de una publicación de solo lectura.

## Puntos a clarificar

- La extensión de publicación es .dint. El visor también lee los archivos publicados con la extensión anterior .dinter.
- **Decisión diferida**. Las próximas versiones definirán sus nuevos componentes y reglas de compatibilidad cuando se especifiquen.
