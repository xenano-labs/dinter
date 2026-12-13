# Edita un Dinter directamente

Pulsa **Editor** desde el lector para editar el documento actual o empezar un borrador. Puedes trabajar sin conectar un proveedor. Abre el asistente de IA desde el mismo editor cuando quieras ayuda.

En la caja de herramientas de Windows, pulsa un elemento para insertarlo en la página seleccionada. Puedes elegir otro bloque desde la página o desde **Estructura del documento**. Ajusta el ancho máximo, la tipografía, los colores y la alineación en **Propiedades**.

- **Tabla** abre una cuadrícula editable. **Importar CSV o Excel** crea una tabla a partir de la primera fila de encabezados. Desde una tabla existente, la misma acción añade filas si los encabezados coinciden. En Excel puedes elegir la hoja. La importación se hace en el equipo, sin IA.
- **Imagen**, **Audio** y **Vídeo** permiten insertar PNG/JPEG, WAV y MP4. Antes de incrustar audio o vídeo verás el tamaño del recurso y una estimación del contenido antes de comprimir. Al guardar se muestra el tamaño del `.dint`. **YouTube** crea un enlace reproducible con conexión.
- Para pedirle a un agente que extraiga información de un PDF, un documento o una imagen, adjunta el archivo en el **Asistente de autoría** y escribe tu petición. El chat incluye como contexto la página o el bloque seleccionado y permite revisar la propuesta antes de aplicarla.

1. Selecciona una página o un bloque. Edita sus campos y pulsa **Aplicar**, o cambia a otra vista para confirmar los cambios. En Windows y Android puedes seleccionar un bloque del árbol. En el editor de escritorio, elige la página y el bloque en los desplegables.
2. Selecciona texto y usa **Negrita**, **Cursiva**, **Código** o **Resaltar**. Puedes elegir **Enlace de texto** y escribir un identificador de página o una URL HTTP(S). Deja el destino vacío para quitar el enlace de la selección.
3. Usa **Subir**, **Bajar** o **Agrupar con el siguiente** para ordenar y combinar bloques. En **Estilo**, ajusta el aspecto y, en los grupos, las columnas y su separación. En Windows, selecciona el documento para encontrar el tema. En Android, selecciónalo desde una página.
4. Usa **Conjunto de datos** para editar las etiquetas, los tipos y las unidades de las columnas o añadir otra columna. En **Gráfico**, elige el conjunto de datos, la categoría de texto y la medida numérica.
5. Usa **Deshacer** o **Rehacer** y abre **Vista previa** para comprobar el resultado con el mismo lector que abre el archivo definitivo. Guarda como `.dint` y vuelve a abrirlo para continuar.

Dinter conserva una copia local de los cambios aplicados y retira esa copia cuando guardas el documento. **Recuperar último borrador** abre la copia válida más reciente de una sesión anterior. Las pulsaciones en un campo que siga pendiente de aplicar y el historial de chat quedan fuera de la copia.

En Android, al pasar a editar otro documento puedes guardar, conservar o descartar el borrador actual. Si lo conservas, **Editor** vuelve a abrirlo al regresar a su documento.

Los documentos v1 se abren y se editan normalmente. Los temas, enlaces dentro del texto, bloques de texto vacíos y gráficos requieren un lector 2.2 o posterior. [Especificación del formato](../Spec/ESPECIFICACION.md#presentación-nativa-v2) · [Ejemplos](../Examples/README.es.md)
