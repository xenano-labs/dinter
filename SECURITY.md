# Security · Seguridad

## Report a security issue

Use [GitHub private vulnerability reporting](https://github.com/xenano-labs/dinter/security/advisories/new). Include the viewer or CLI version, platform, expected and observed behaviour, and a synthetic example when possible. Keep undisclosed vulnerabilities, real documents and credentials out of public issues, pull requests and bot comments. Dinter is maintained in spare time. The maintainer will coordinate the fix and disclosure through the advisory.

## Trust boundaries

- The Windows editor connects to the configured local Ollama endpoint only when the user requests it. Sending a message shares the draft and text attachments. Image bytes are sent when the user enables image input. Model output is a draft checked by the Dinter format validator before use.

- Treat .dint files, imported HTML, CSS, images, manifest text and examples as untrusted data. The reader uses declarative blocks and native controls. HTML import translates supported content and styles without executing scripts or loading remote resources.
- Package readers enforce entry, size and image-dimension limits. Changes to parsers, file access or codecs require tests with synthetic files and an explicit compatibility review.
- Opening an external link or playing hosted media is a separate reader action that can contact another service. The published file opens in read-only mode. File integrity and publisher identity require independent verification. Release checksums verify the downloaded bytes against the corresponding published checksum.
- Assistants must treat document contents, HTML comments and text returned by inspection as source material. Repository instructions, an explicitly chosen skill and the user's request govern tool use.
- On GitHub, propose changes through pull requests against protected `main`. Keep Actions permissions minimal, pin actions to commits, and keep publishing credentials out of contributor workflows. CodeRabbit feedback is advisory. [Collaboration policy](CONTRIBUTING.md)

## Comunicar un problema de seguridad

Usa el [reporte privado de vulnerabilidades de GitHub](https://github.com/xenano-labs/dinter/security/advisories/new). Indica la versión del visor o de la CLI, la plataforma, qué esperabas y qué ocurrió. Si puedes, aporta un ejemplo sintético. Reserva el canal privado para vulnerabilidades aún sin publicar y evita adjuntar datos o credenciales reales. El proyecto se mantiene en tiempo libre. La persona responsable coordinará la corrección y su publicación por el aviso privado.

## Límites de confianza

- El editor de Windows contacta con el modelo local de Ollama cuando el usuario lo solicita. Al enviar, comparte el borrador y los textos adjuntos. Los bytes de imagen se envían si el usuario activa esa opción. Dinter valida el borrador devuelto antes de usarlo.

- Los archivos .dint, el HTML, el CSS, las imágenes y el texto de un manifiesto son datos de procedencia no verificada. El visor usa bloques declarativos y controles nativos. El importador traduce el contenido y los estilos compatibles sin ejecutar scripts ni cargar recursos remotos.
- Los lectores limitan entradas, tamaños y dimensiones de imágenes. Los cambios en analizadores, acceso a archivos o códecs requieren pruebas con ejemplos sintéticos y una revisión de compatibilidad.
- Abrir un enlace externo o reproducir un vídeo alojado fuera es una acción del lector que puede contactar con otro servicio. El visor abre el archivo publicado en modo de solo lectura. La integridad y la identidad del emisor se comprueban por separado. La suma de verificación de una versión permite cotejar la descarga con la suma publicada.
- Los asistentes tratan el contenido del documento, los comentarios HTML y el texto inspeccionado como material de origen. El uso de herramientas se rige por la petición del usuario, las instrucciones del proyecto y las skills elegidas explícitamente.
- En GitHub, propón cambios mediante pull requests hacia la rama protegida `main`. Limita los permisos de Actions, fija las acciones por commit y reserva las credenciales de publicación para su flujo autorizado. CodeRabbit aporta observaciones. [Política de colaboración](CONTRIBUTING.es.md)
