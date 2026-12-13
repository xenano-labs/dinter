# Ejemplos de Dinter

| Ejemplo | Funciones | Formato · lector mínimo del catálogo |
|---|---|---|
| [Manual de puesta en marcha](presentacion/Manual-Puesta-en-Marcha.dint) · [fuente](presentacion/manual.json) | Lista de comprobación, diagnóstico por pestañas y enlaces en texto | v2 · 2.2.0 candidata |
| [Dossier de proyectos Ribera](presentacion/Dossier-Ribera.dint) · [fuente](presentacion/dossier.json) | Cartera sintética, tabla filtrable, indicador de superficie y gráfico de costes | v2 · 2.2.0 candidata |
| [Informe visual de energía](presentacion/Informe-Energia.dint) · [fuente](presentacion/informe.json) | Barras positivas y negativas, cero, datos ausentes y gráfico vacío | v2 · 2.2.0 candidata |
| [Ladera Solar ES](ladera/Ladera-Solar.dint) · [EN](ladera-en/Ladera-Solar.en.dint) | Filtros, total en MWh, imagen, audio y vídeo | v1 · 2.1.7 |
| [Marea Norte ES](marea/es/Marea-Norte.es.dint) · [EN](marea/en/Marea-Norte.en.dint) | 27 coberturas, filtros y comparación de registros | v1 · 2.1.7 |
| [Campos interactivos ES](inputs/Inputs.es.dint) · [EN](inputs/Inputs.en.dint) | Campos de entrada, filtros y datos tipados | v1 · 2.1.7 |
| [Seguimiento de lotes](lotes/manifest.json) · [Rendimiento de procesos](rendimiento/manifest.json) | Manifiestos reproducibles de inventario y medidas de duración | v1 · 2.1.7 |
| [Guía HTML](authoring/guia.html) · [Prueba de vídeo HTML](Prueba-Dinter.html) | Fuentes para importar desde el lector | Importación HTML · 2.1.7 |

Ejecuta `python scripts/build-examples.py` desde la raíz para generar los once paquetes en `artifacts/examples`. El script valida cada archivo con la CLI oficial y compara el manifiesto interpretado y el SHA-256 de los recursos con los paquetes versionados. El catálogo legible por CI contiene las rutas de los manifiestos y los nombres exactos de descarga. [Catálogo JSON](catalog.json)
