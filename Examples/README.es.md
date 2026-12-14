# Ejemplos de Dinter

## Dinter 3 en desarrollo

Los siguientes ejemplos requieren la rama v3. Todos se pueden abrir sin conexión con el lector adecuado.

- [Luz de patio](v3/Cinema-es.dint) · [fuente](v3/Cinema-es.json). Prueba el simulador, el mapa por ramas y el filtro de gastos. El subtotal responde al filtro y el saldo incluye todas las partidas.
- [Envíos](v3/Decision-es.dint) · [fuente](v3/Decision-es.json). Con 40 envíos y 3 días de plazo aparecen dos rutas de 90 y 110 €.
- [Equipos de campo](v3/Catalog-es.dint) · [fuente](v3/Catalog-es.json). Prueba 15 horas para ver la explicación de una selección vacía.
- [Energía solar](ladera/Lesson-es.dint) · [fuente](ladera/Lesson-es.json). Introduce 36 para completar el ejercicio.

## Ejemplos publicados

Descarga un archivo `.dint` y ábrelo en Dinter para probarlo. [Instaladores](../README.es.md#descargar-dinter-222-preview) · [SHA-256](https://github.com/xenano-labs/dinter/releases/download/v2.2.2/SHA256SUMS.txt)

| Ejemplo | Funciones | Formato · lector mínimo del catálogo |
|---|---|---|
| [Manual de puesta en marcha](https://github.com/xenano-labs/dinter/releases/download/v2.2.2/Manual-Puesta-en-Marcha.dint) · [fuente](presentacion/manual.json) | Lista de comprobación, diagnóstico por pestañas y enlaces en texto | v2 · 2.2.0 |
| [Dossier de proyectos Ribera](https://github.com/xenano-labs/dinter/releases/download/v2.2.2/Dossier-Ribera.dint) · [fuente](presentacion/dossier.json) | Cartera sintética, tabla filtrable, indicador de superficie y gráfico de costes | v2 · 2.2.0 |
| [Informe visual de energía](https://github.com/xenano-labs/dinter/releases/download/v2.2.2/Informe-Energia.dint) · [fuente](presentacion/informe.json) | Barras positivas y negativas, cero, datos ausentes y gráfico vacío | v2 · 2.2.0 |
| [Ladera Solar ES](https://github.com/xenano-labs/dinter/releases/download/v2.2.2/Ladera-Solar.es.dint) · [EN](https://github.com/xenano-labs/dinter/releases/download/v2.2.2/Ladera-Solar.en.dint) | Filtros, total en MWh, imagen, audio y vídeo | v1 · 2.1.7 |
| [Marea Norte ES](https://github.com/xenano-labs/dinter/releases/download/v2.2.2/Marea-Norte.es.dint) · [EN](https://github.com/xenano-labs/dinter/releases/download/v2.2.2/Marea-Norte.en.dint) | 27 coberturas, filtros y comparación de registros | v1 · 2.1.7 |
| [Campos interactivos ES](https://github.com/xenano-labs/dinter/releases/download/v2.2.2/Inputs.es.dint) · [EN](https://github.com/xenano-labs/dinter/releases/download/v2.2.2/Inputs.en.dint) | Campos de entrada, filtros y datos tipados | v1 · 2.1.7 |
| [Seguimiento de lotes](https://github.com/xenano-labs/dinter/releases/download/v2.2.2/Seguimiento-Lotes.dint) · [fuente](lotes/manifest.json) | Filtra el inventario por estado y compara lotes. | v1 · 2.1.7 |
| [Rendimiento de procesos](https://github.com/xenano-labs/dinter/releases/download/v2.2.2/Rendimiento-Procesos.dint) · [fuente](rendimiento/manifest.json) | Compara medidas de duración. | v1 · 2.1.7 |

Ejecuta `python scripts/build-examples.py` desde la raíz para generar los once paquetes en `artifacts/examples`. El script valida cada archivo con la CLI oficial y compara el manifiesto interpretado y el SHA-256 de los recursos con los paquetes versionados. El catálogo legible por CI contiene las rutas de los manifiestos y los nombres exactos de descarga. [Catálogo JSON](catalog.json)
