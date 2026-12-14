# Dinter Web 0.1.0 · Cobertura / Coverage

El motor procesa el modelo v2. El HTML portátil contiene el ejemplo completo. Para probarlo sin una visita anterior, copia solo Dinter.html en una carpeta vacía y ábrelo sin red en un perfil nuevo. La carpeta site permite la lectura alojada. En pruebas, el sitio se sirve desde http://127.0.0.1:4189/view/ y los anfitriones desde los puertos 4188 y 4187. El origen autorizado de prueba solo existe en el fichero generado para pruebas.

## Funciones y referencia de prueba / Feature checks

| Bloques | Caso de prueba | Resultado esperado |
| --- | --- | --- |
| image, text, group | Umbra | Ilustración de portada, texto y columnas que se apilan en móvil |
| selector, table, metric | Umbra | Costa reduce los seis miradores a dos, máximo 98 s. Comparación con Cala Bruma |
| tabs, audio, video | Umbra | Totalidad, audio de 8 s, vídeo de 7 s o alternativa de descarga |
| link, section, progress | Umbra | Enlaces internos, búsqueda de «impresión» en el cuaderno y escala de progreso |
| input | Campos y cuaderno | text, multiline, number, range, date, time, email, tel, url, color, checkbox y switch |
| chart | Serie | La suma filtrada pasa de 70 a 30 en ambas páginas. El gráfico del conjunto conserva el valor 40 |
| metric | Campos y precisión | count, sum, min, max, average, números negativos, nulos, decimales y enteros mayores que 2⁵³ |

## Plataformas / Platforms

| Equipo | Automatización | Pendiente |
| --- | --- | --- |
| Windows | Playwright con Chromium, Firefox y WebKit. HTML local y sitio estático | Lectores de pantalla y apertura con cada gestor de archivos |
| Linux | Flujo Web reader en Ubuntu con los tres motores | Ver resultado por revisión en Actions y probar apertura de escritorio |
| macOS | Pendiente de ejecución nativa | Safari y otros navegadores, local y alojado |
| Android, iPhone, iPad | Adaptación de anchura comprobada en ventanas de escritorio | Gestor de archivos, navegador, tacto y reproducción en dispositivos reales |

Las capturas de 320, 390, 768 y 1440 píxeles comprueban la adaptación de la interfaz. WebKit automatizado en Windows ofreció la descarga de los medios de Umbra. Chromium y Firefox los reprodujeron. El resultado depende del sistema y del códec. En cada dispositivo real se deben probar selección, lectura sin red, persistencia, marcadores, zoom del 200 %, teclado, tecnología de asistencia y medios. Adjuntar revisión, huellas, versiones, URL final y capturas. Conservar como pendientes las filas que no se hayan ejecutado.

The desktop suite checks the portable file offline and the hosted reader on a subpath. Width tests do not certify mobile file handling or Safari. The Windows WebKit test exercised the download alternative for audio and video. Check Actions for per-revision Linux results. Real devices, assistive technology and system file associations require separate verification.

## Mantenimiento / Maintenance

El lector valida paquetes en un Worker. El límite es de 64 MiB para el archivo y para el contenido expandido, 8 MiB para el directorio, 4 MiB para el manifiesto y 24 MiB por recurso. El decodificador brotli-dec-wasm/web se incluye por su interfaz de flujo, que permite limitar la salida y comprobar fin y bytes consumidos. Para actualizarlo, revisar el código y los avisos de licencia de la nueva versión, fijar la dependencia y el lockfile, cotejar el binario con el paquete de origen y actualizar el SHA-256 de build.mjs. Repetir las pruebas de archivos dañados, medios y tamaño expandido antes de distribuir.

The Brotli decoder is built into the HTML. Review source, provenance and license before changing the pinned npm version and the WASM digest in build.mjs. Re-run malformed input, offline and high expansion tests. The benchmark records five cold profiles per sample, median and slowest opening. JS heap snapshots exclude some native allocations and do not measure peak process memory.
