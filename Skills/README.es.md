# Skills para crear con Dinter

[English](README.md) · [Volver a Dinter](../README.es.md) · [Sumas SHA-256](https://github.com/xenano-labs/dinter/releases/latest/download/Dinter-SHA256.txt)

Una skill reúne instrucciones y ejemplos que un agente puede consultar al preparar un documento. La usa el autor. Para abrir el resultado solo necesitas Dinter y el archivo `.dint`.

| Descarga | Cuándo usarla | Una petición para empezar |
|---|---|---|
| [dinter-documents.zip](https://github.com/xenano-labs/dinter/releases/latest/download/dinter-documents.zip) · [Ver instrucciones](../.agents/skills/dinter-documents/SKILL.md) | Crear, revisar y leer documentos de cualquier género. Incluye el esquema y manifiestos de referencia. | «Crea un .dint con estas dos recetas. Ajusta la compra al número de invitados». |
| [dinter-relatos.zip](https://github.com/xenano-labs/dinter/releases/latest/download/dinter-relatos.zip) · [Ver instrucciones](dinter-relatos/SKILL.md) | Dar forma a una novela de lectura continua o a una historia con decisiones. Incluye el relato del tren con su ilustración y su audio. | «Conserva el relato y deja que el lector descubra las cartas del protagonista a su ritmo». |
| [dinter-direccion-creativa.zip](https://github.com/xenano-labs/dinter/releases/latest/download/dinter-direccion-creativa.zip) · [Ver instrucciones](dinter-direccion-creativa/SKILL.md) | Dar forma a un guion y coordinar tus propios medios respetando el original. Para los efectos y la memoria de visitas usa una compilación actualizada. | «Conserva mis cartelas. Al volver de la segunda sala, permite descubrir una grabación en la primera». |

<a id="instalacion"></a>
## Instala una skill en tu agente

Descarga uno de los ZIP de arriba y extrae la carpeta completa en la ubicación de tu agente. Si trabajas con el código de esta rama, usa los ZIP de esta carpeta. No sobrescribas una skill que hayas personalizado. `~` representa tu carpeta de usuario.

| Agente | Dónde colocar la carpeta | Cómo empezar |
|---|---|---|
| [Codex](https://developers.openai.com/codex/skills/) | `.agents/skills/` del proyecto | Escribe `$dinter-documents` y tu petición |
| [OpenCode](https://opencode.ai/docs/skills/) | `.opencode/skills/` del proyecto | Pide que use la skill por su nombre |
| [Claude Code](https://code.claude.com/docs/en/skills) | `.claude/skills/` del proyecto | Escribe `/dinter-documents` y tu petición |
| [OpenClaw](https://docs.openclaw.ai/tools/skills) | `skills/` del espacio de trabajo | Pide que use la skill por su nombre |
| [Hermes Agent](https://hermes-agent.nousresearch.com/docs/user-guide/features/skills) | `~/.hermes/skills/` | Pide que use la skill por su nombre |

Por ejemplo, en OpenCode debe quedar `.opencode/skills/dinter-documents/SKILL.md`, con `scripts/` y `references/` al lado del archivo. Para cambiar de especialidad, sustituye `dinter-documents` por `dinter-relatos` o `dinter-direccion-creativa`. Abre una conversación nueva y comprueba que el agente reconoce el nombre.

> Usa dinter-documents. Crea una lección de dos páginas sobre el ciclo del agua con estos apuntes. Verifica el archivo y entrégame el .dint. Si el chat bloquea la extensión, adjunta el ZIP que contiene solo ese documento.

El agente necesita permiso para leer tus materiales, ejecutar el empaquetador y escribir la entrega. Cada ZIP incluye el SDK de Python y `scripts/deliver.py`. El entorno del agente necesita Python 3.10 o posterior con Brotli y jsonschema. También puede usar otro [SDK](../Sdk/README.es.md) o la [CLI](../Tool/Program.cs). Decide qué archivos puede compartir con el modelo. Si solo devuelve texto, usa el asistente de Dinter con un proveedor conectado.

Abre el archivo o el ZIP en **Abrir documento**. Revisa contenido, controles y medios antes de compartir. [Pruebas realizadas y límites](../Tests/AgentChecks/Skills.es.md).

El asistente de Dinter ya incluye las instrucciones generales. Los ZIP son para agentes externos. Dinter no importa skills adicionales desde el editor.

## Comparte tu propia especialidad

Imagina una clase, un manual o una visita guiada. Describe qué debería hacer el lector, qué cambia al hacerlo y cómo comprobar el resultado. Crea una carpeta con un nombre propio, por ejemplo `dinter-museos`, y un archivo `SKILL.md` en UTF-8.

```markdown
---
name: dinter-museos
description: Crea visitas interactivas a exposiciones en formato .dint.
---

Pregunta qué piezas se pueden mostrar si falta esa información.
Ofrece dos recorridos según el tiempo disponible.
Incluye una descripción de cada imagen y una vuelta al índice.
Prueba ambos recorridos y verifica que todas las imágenes se abran sin conexión.
```

Prueba la skill en una conversación nueva con una petición corta. Comparte las instrucciones, una muestra que tengas permiso para distribuir y los pasos para comprobarla. Usa rutas relativas y conserva las licencias. Evita incluir claves, datos privados y descargas automáticas.

Para proponerla en el repositorio sigue la [guía de contribución](../CONTRIBUTING.es.md). Si modificas una de las skills distribuidas, ejecuta `python Skills/build.py` desde la raíz y luego `python Skills/build.py --check` para comprobar los ZIP y sus huellas.
