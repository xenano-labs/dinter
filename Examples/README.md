# Dinter examples

| Example | Features | Format · catalogue reader baseline |
|---|---|---|
| [Commissioning manual](presentacion/Manual-Puesta-en-Marcha.dint) · [source](presentacion/manual.json) | Checklist, troubleshooting tabs and inline links | v2 · 2.2.0 candidate |
| [Ribera projects dossier](presentacion/Dossier-Ribera.dint) · [source](presentacion/dossier.json) | Synthetic portfolio, filterable table, area metric and cost chart | v2 · 2.2.0 candidate |
| [Visual energy report](presentacion/Informe-Energia.dint) · [source](presentacion/informe.json) | Positive and negative bars, zero, missing data and an empty chart | v2 · 2.2.0 candidate |
| [Ladera Solar EN](ladera-en/Ladera-Solar.en.dint) · [ES](ladera/Ladera-Solar.dint) | Filters, MWh totals, image, audio and video | v1 · 2.1.7 |
| [North Marea EN](marea/en/Marea-Norte.en.dint) · [ES](marea/es/Marea-Norte.es.dint) | 27 coverage records, filters and record comparison | v1 · 2.1.7 |
| [Interactive fields EN](inputs/Inputs.en.dint) · [ES](inputs/Inputs.es.dint) | Input fields, filters and typed data | v1 · 2.1.7 |
| [Batch tracking](lotes/manifest.json) · [Process performance](rendimiento/manifest.json) | Reproducible inventory and duration manifests | v1 · 2.1.7 |
| [HTML guide](authoring/guia.html) · [HTML video sample](Prueba-Dinter.html) | Source files for the import command | HTML import · 2.1.7 |

Run `python scripts/build-examples.py` from the repository root to generate all eleven packages in `artifacts/examples`. The script validates each file through the official CLI and checks the interpreted manifest and each resource SHA-256 against tracked packages. The machine-readable catalogue lists the sources and download names used by CI. [JSON catalogue](catalog.json)
