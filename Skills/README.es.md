# Skills para crear con Dinter

[English](README.md) · [Volver a Dinter](../README.es.md) · [Sumas SHA-256](https://github.com/xenano-labs/dinter/releases/download/v3.1.1/SHA256SUMS.txt)

Una skill reúne instrucciones y ejemplos que un agente puede consultar al preparar un documento. La usa el autor. Para abrir el resultado solo necesitas Dinter y el archivo `.dint`.

| Descarga | Cuándo usarla | Una petición para empezar |
|---|---|---|
| [dinter-documents.zip](https://github.com/xenano-labs/dinter/releases/download/v3.1.1/dinter-documents.zip) · [Ver instrucciones](../.agents/skills/dinter-documents/SKILL.md) | Crear, revisar y leer documentos de cualquier género. Incluye el esquema y manifiestos de referencia. | «Crea un .dint con estas dos recetas. Ajusta la compra al número de invitados». |
| [dinter-relatos.zip](https://github.com/xenano-labs/dinter/releases/download/v3.1.1/dinter-relatos.zip) · [Ver instrucciones](dinter-relatos/SKILL.md) | Dar forma a una novela de lectura continua o a una historia con decisiones. Incluye el relato del tren con su ilustración y su audio. | «Conserva el relato y deja que el lector descubra las cartas del protagonista a su ritmo». |
| [dinter-direccion-creativa.zip](https://github.com/xenano-labs/dinter/releases/download/v3.1.1/dinter-direccion-creativa.zip) · [Ver instrucciones](dinter-direccion-creativa/SKILL.md) | Dar forma a un guion y coordinar tus propios medios respetando el original. Para los efectos y la memoria de visitas usa una compilación actualizada. | «Conserva mis cartelas. Al volver de la segunda sala, permite descubrir una grabación en la primera». |

## Usar una skill

1. Revisa las instrucciones. Si tu agente admite importar skills en ZIP, usa el archivo descargado. Si trabaja con carpetas, extrae el ZIP y conserva la carpeta que contiene `SKILL.md` junto a sus referencias. En un proyecto de Codex puedes colocarla en `.agents/skills/` si aún no existe. En este repositorio la general ya está ahí.
2. En un agente compatible, invoca `$dinter-direccion-creativa`, `$dinter-documents` o `$dinter-relatos` y escribe tu petición. También puedes facilitar los archivos como instrucciones de autoría si el agente acepta adjuntos. Elige qué material puede utilizar y compartir.
3. Cada descarga incluye el SDK de Python y `scripts/deliver.py`. El agente necesita Python 3.10 o posterior con Brotli y jsonschema, o bien otro [SDK](../Sdk/README.es.md) o la [CLI](../Tool/Program.cs). Pide el `.dint` como adjunto y, si el chat restringe la extensión, un ZIP que contenga solo el documento. En Dinter 3.1.1, selecciona ese ZIP en **Abrir documento**. Si el chat solo devuelve texto, usa el asistente de Dinter para crear y guardar el archivo con un proveedor conectado.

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
