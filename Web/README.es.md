# Visor web de Dinter

Abre **Dinter.html** en un navegador moderno y pulsa **Abrir archivo** o arrastra un `.dint` v2. Puedes copiar el HTML y tus documentos en una memoria USB. El visor funciona sin instalación, cuentas, servidor ni una primera visita con conexión. Si el dispositivo muestra una vista previa del HTML, prueba la opción de abrirlo con un navegador. Algunos gestores móviles solo ofrecen una vista previa. La variante alojada requiere acceder al servidor para la carga inicial.

El archivo de ejemplo **Umbra** viene dentro del HTML. Se entrega también por separado. Sus datos son ficticios. Elige Costa, selecciona ambos miradores y pulsa Comparar. Abre la segunda página para ver el tránsito y escuchar la composición. El menú permite descargar el ejemplo o volver a abrirlo.

## Lectura y privacidad

- El índice, las flechas y la búsqueda permiten recorrer el documento. Usa Ctrl+F o Cmd+F para buscar. Los resultados incluyen contenido plegado. El modo inmersivo se activa desde la barra o el menú. Pulsa Esc o toca una zona libre para recuperar los controles.
- La memoria automática conserva la posición, selectores y configuración de las tablas en el navegador cuando existe almacenamiento local. Los campos escritos y las búsquedas se mantienen solo en la sesión. En equipos compartidos usa **Olvidar y desactivar memoria**. Si el navegador bloquea el almacenamiento, exporta tus marcadores antes de salir.
- Para cambiar de dispositivo, exporta los marcadores desde el panel y lleva el pequeño JSON junto al archivo original. Abre ese mismo documento e importa el JSON. Puede cambiar de nombre. Los marcadores se verifican con la huella SHA-256 y contienen sus nombres y destinos. No incluyas información sensible en los nombres. Una nueva edición con bytes distintos necesita otros marcadores.
- El visor portátil no realiza solicitudes de red. Los enlaces y vídeos externos requieren conexión y una acción expresa. Si el navegador no puede reproducir un medio incluido se ofrece guardarlo por separado. El contenedor carece de cifrado.
- La interfaz se adapta al español o al inglés del navegador. Se mantienen los textos y unidades del documento. Los controles de autoría corresponden al editor.

## Distribución

Descarga **Dinter-Web** de una ejecución correcta del flujo Web reader o genera tu propia copia. El paquete contiene el HTML, el ejemplo, la carpeta estática `site/` y las licencias. Para abrir desde un enlace, copia el contenido de `site/` en un servidor HTTPS. Un enlace como `https://lector.example/index.html#src=./guia.dint` apunta a un documento que el editor aloja junto al visor. Consulta [la guía de integración](INTEGRATION.md) para el uso con otras aplicaciones.

## Compilación desde el repositorio

Desde `Web/`, con Node.js 22 y npm, ejecuta los comandos siguientes.

```sh
npm ci --ignore-scripts
npm run build
npx playwright install chromium firefox webkit
npm test
npm run bench
npm run serve
```

La salida está en `dist/`. El servidor de prueba escucha en `http://127.0.0.1:4189/view/`. Ciérralo antes de las pruebas, que utilizan también los puertos 4187 y 4188. El HTML portátil se prueba por su URL local de archivo. El banco de pruebas registra cinco aperturas por caso con perfiles nuevos, incluyendo un paquete que se expande a 63 MiB. La memoria JS indicada por el navegador es orientativa.

Para regenerar Umbra, compila primero la herramienta con `dotnet build Tool -c Release` desde la raíz y ejecuta `npm run example` en `Web/` con Chromium de Playwright instalado. El generador produce el paisaje y la secuencia mediante Canvas, codifica el vídeo con FFmpeg y sintetiza el sonido PCM. El proyecto de ejemplo utiliza la licencia del repositorio. La disponibilidad de fuentes del sistema afecta al rasterizado. Genera el archivo una sola vez por entrega y reutiliza sus bytes para conservar los marcadores. No se requiere .NET ni FFmpeg para usar el visor ni para compilarlo con el ejemplo incluido.
