# Edita un Dinter directamente

## Empieza con tus datos

Con el asistente conectado, prueba «Créame un .dint para comparar plazos de entrega. Norte tarda 3 días, Sur 7 días y Este 5 días». Puedes empezar con texto y datos, sin PDF. Abre el [ejemplo terminado](../Examples/plazos/Plazos-de-entrega.dint), comprueba los números en la tabla, ordénala y selecciona dos opciones. Si hay condiciones especiales, inclúyelas en la petición.

Puedes añadir PNG, JPEG, WAV y MP4 locales. Revisa las imágenes que autorizas a enviar al proveedor. Guarda el documento, vuelve a abrirlo y prueba los medios sin conexión.

En las propiedades de presentación elige Atlas, Folio o Grove para el documento. En un bloque de texto puedes aplicar un estilo de título, subtítulo, entradilla, cuerpo, destacado o pie. Comprueba el resultado en la vista previa y usa Deshacer si quieres recuperar el estilo anterior.

Pulsa **Editor** desde el lector para editar el documento actual o empezar un borrador. Puedes trabajar sin conectar un proveedor. Si quieres ayuda, conecta un modelo en **Proveedor de IA** (en Android, dentro de **⋮**). Aparecerá **Asistente de autoría** en escritorio o **IA** en Android.

En **Diseño** de Windows, arrastra un control desde **Herramientas** hasta el lienzo. La línea indica dónde se insertará. El recuadro indica que se soltará dentro de una sección o un grupo. También puedes pulsar la herramienta para insertarla junto a la selección actual. Selecciona un bloque directamente en la página para editarlo o ajustar sus **Propiedades**. Arrastra el tirador inferior para cambiar el ancho de un contenedor. Al estrecharlo, el texto se ajusta y los bloques se distribuyen en menos columnas cuando hace falta.

- **Tabla** abre una cuadrícula editable. **Importar CSV o Excel** crea una tabla a partir de la primera fila de encabezados. Desde una tabla existente, la misma acción añade filas si los encabezados coinciden. En Excel puedes elegir la hoja. La importación se hace en el equipo, sin IA.
- **Campo**, **Selector**, **Progreso**, **Indicador** y **Pestañas** insertan controles interactivos. En **Propiedades** puedes configurar entradas y opciones, calcular indicadores sobre las filas visibles de una tabla y vincular filtros de tabla a campos o selectores.
- **Imagen**, **Audio** y **Vídeo** permiten insertar PNG/JPEG, WAV y MP4. Antes de incrustar audio o vídeo verás el tamaño del recurso y una estimación del contenido antes de comprimir. Al guardar se muestra el tamaño del `.dint`. **YouTube** crea un enlace reproducible con conexión.
- Para pedirle a un agente que extraiga información de un PDF, un documento o una imagen, adjunta el archivo en el **Asistente de autoría** y escribe tu petición. El chat incluye como contexto la página o el bloque seleccionado y permite revisar la propuesta antes de aplicarla.

1. Selecciona una página o un bloque. Edita sus campos y pulsa **Aplicar** o abre otra vista para confirmar los cambios. En Linux, arrastra desde la caja lateral como en Windows. En Android, abre **Caja de herramientas** para insertar y toca un bloque del lienzo para abrir sus propiedades. **Estructura del documento** permite localizar un bloque en documentos largos.
2. Usa **Negrita**, **Cursiva**, **Código** o **Resaltar** para aplicar formato a la selección o al párrafo del cursor. En Windows verás el formato mientras escribes. Usa **Enlace de texto** para elegir una página del documento o poner una dirección externa. Deja ambos campos vacíos para quitar el enlace. En Android y Linux puedes introducir directamente un identificador de página o una dirección.
3. Usa **Subir**, **Bajar** o **Agrupar con el siguiente** para ordenar y combinar bloques. En **Estilo**, ajusta el aspecto y, en los grupos, las columnas y su separación. En Windows, selecciona el documento para encontrar el tema. En Android, selecciónalo desde una página.
4. Usa **Conjunto de datos** para editar las etiquetas, los tipos y las unidades de las columnas o añadir otra columna. En **Gráfico**, elige el conjunto de datos, la categoría de texto y la medida numérica.
5. Usa **Deshacer** o **Rehacer** y abre **Vista previa** para comprobar el resultado con el mismo lector que abre el archivo definitivo. Guarda como `.dint` y vuelve a abrirlo para continuar.

Dinter conserva una copia local de los cambios aplicados y retira esa copia cuando guardas el documento. **Recuperar último borrador** abre la copia válida más reciente de una sesión anterior. Las pulsaciones en un campo que siga pendiente de aplicar y el historial de chat quedan fuera de la copia.

En Android, al pasar a editar otro documento puedes guardar, conservar o descartar el borrador actual. Si lo conservas, **Editor** vuelve a abrirlo al regresar a su documento.

Los documentos v1 se abren y se editan normalmente. Los temas, enlaces dentro del texto, bloques de texto vacíos y gráficos requieren un lector 2.2 o posterior. [Especificación del formato](../Spec/ESPECIFICACION.md#presentación-nativa-v2) · [Ejemplos](../Examples/README.es.md)
