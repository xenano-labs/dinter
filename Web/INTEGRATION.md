# Integración del visor · Embedding Dinter

## Español

Sirve la carpeta `site/` desde un origen HTTPS exclusivo para el lector. Conserva los archivos sin reescribir los scripts, ya que el HTML verifica su hash. Para integrar un documento basta con un iframe. El servidor del documento debe permitir la lectura desde el origen del visor mediante CORS si son distintos. El lector omite credenciales, rechaza redirecciones y no proporciona alojamiento. Evita información confidencial en enlaces. Si el enlace falla, el lector puede abrir el archivo localmente.

La API está deshabilitada por defecto. Para habilitarla compila con `DINTER_PARENTS` configurada como lista de orígenes HTTPS exactos separados por comas. Usa un origen independiente para la página que integra el visor. Sirve `dinter.js` con el tipo JavaScript adecuado y permiso CORS para el integrador, o copia el módulo al sitio anfitrión. El lector solo admite la integración profesional en un marco de primer nivel, con un documento cargado mediante enlace. Nunca solicita permisos del micrófono o de la cámara.

## English

Serve `site/` on a dedicated HTTPS origin. Keep script contents intact for the embedded hash check. For basic display use an iframe. Cross-origin document servers must allow the viewer origin via CORS. Requests omit credentials and reject redirects. The publisher manages file hosting. Keep secrets out of links. If a link fails, users can open a local file.

Messaging is off by default. To enable it, build with `DINTER_PARENTS` set to exact comma-separated HTTPS origins. The parent must be on a different origin. Serve `dinter.js` with a JavaScript content type and CORS for that parent or copy the module to the parent site. The API requires a direct child frame displaying a linked document. Local file sessions cannot be queried.

## Ejemplo · Example

```powershell
$env:DINTER_PARENTS = 'https://portal.example'
npm run build
```

```html
<iframe id="reader" title="Umbra" src="https://lector.example/index.html#src=./Umbra.dint"></iframe>
<button id="share" type="button">Compartir paisaje</button>
<output id="result"></output>
<script type="module">
  import { connect } from "./dinter.js"
  const api = connect(document.getElementById("reader"))
  document.getElementById("share").onclick = async () => {
    const response = await api.requestShare(["paisaje"])
    document.getElementById("result").textContent =
      response.status === "approved" ? response.values.paisaje : response.status
  }
</script>
```

Coloca el archivo de ejemplo junto a `index.html`. Sustituye los dominios de ejemplo por los tuyos. / Place the example next to `index.html` and replace the example domains.

| API | Efecto / Effect |
|---|---|
| `api.ready()` | Consulta la disponibilidad después de cargar el marco. Returns ready or unavailable. |
| `api.goTo("cuaderno")` | Abre una página por ID. Navigates by page ID. |
| `api.requestShare(["paisaje"])` | Solicita valores de campos o etiquetas seleccionadas. Returns a promise with a request ID. |
| `api.cancel(request.id)` | Cancela una solicitud pendiente. Cancels a pending request. |
| `api.dispose()` | Retira el canal al desmontar el visor. Releases the channel. |

El visor presenta el origen de destino y los valores en una ventana separada. Cada envío exige una autorización nueva. Una denegación, caducidad, bloqueo de ventana o cambio de página invalida el envío. El modo de lectura sigue disponible. El integrador debe permitir ventanas emergentes para compartir y descargas para exportar. No se admiten orígenes comodín.

The viewer shows the destination and values in a separate window. Approval applies once. Denial, timeout, a blocked popup or navigation invalidates the request while reading remains available. Allow popups for sharing and downloads for export. Wildcard origins are not supported. Use an isolated origin for the viewer. Keep the confirmation page free of third-party scripts and prevent framing it with a server policy such as `Content-Security-Policy: frame-ancestors 'none'`.
