# Dinter examples

## Dinter 3 in development

These examples need the v3 branch. Open them offline with its reader.

- [Courtyard lights](v3/Cinema-en.dint) · [source](v3/Cinema-en.json). Try changing ticket sales, exploring the topic map and filtering costs. The filtered subtotal and overall balance have different scopes.
- [Deliveries](v3/Decision-en.dint) · [source](v3/Decision-en.json). Set 40 deliveries and a 3-day deadline to see two routes at 90 and 110 euros.
- [Field equipment](v3/Catalog-en.dint) · [source](v3/Catalog-en.json). Try 15 hours to see why no kit matches.
- [Solar energy](ladera/Lesson-en.dint) · [source](ladera/Lesson-en.json). Enter 36 to complete the exercise.

## Published examples

Download a `.dint` file and open it in Dinter. [Installers](../README.md#download-dinter-222-preview) · [SHA-256](https://github.com/xenano-labs/dinter/releases/download/v2.2.2/SHA256SUMS.txt)

| Example | Features | Format · catalogue reader baseline |
|---|---|---|
| [Commissioning manual](https://github.com/xenano-labs/dinter/releases/download/v2.2.2/Manual-Puesta-en-Marcha.dint) · [source](presentacion/manual.json) | Checklist, troubleshooting tabs and inline links | v2 · 2.2.0 |
| [Ribera projects dossier](https://github.com/xenano-labs/dinter/releases/download/v2.2.2/Dossier-Ribera.dint) · [source](presentacion/dossier.json) | Synthetic portfolio, filterable table, area metric and cost chart | v2 · 2.2.0 |
| [Visual energy report](https://github.com/xenano-labs/dinter/releases/download/v2.2.2/Informe-Energia.dint) · [source](presentacion/informe.json) | Positive and negative bars, zero, missing data and an empty chart | v2 · 2.2.0 |
| [Ladera Solar EN](https://github.com/xenano-labs/dinter/releases/download/v2.2.2/Ladera-Solar.en.dint) · [ES](https://github.com/xenano-labs/dinter/releases/download/v2.2.2/Ladera-Solar.es.dint) | Filters, MWh totals, image, audio and video | v1 · 2.1.7 |
| [North Marea EN](https://github.com/xenano-labs/dinter/releases/download/v2.2.2/Marea-Norte.en.dint) · [ES](https://github.com/xenano-labs/dinter/releases/download/v2.2.2/Marea-Norte.es.dint) | 27 coverage records, filters and record comparison | v1 · 2.1.7 |
| [Interactive fields EN](https://github.com/xenano-labs/dinter/releases/download/v2.2.2/Inputs.en.dint) · [ES](https://github.com/xenano-labs/dinter/releases/download/v2.2.2/Inputs.es.dint) | Input fields, filters and typed data | v1 · 2.1.7 |
| [Batch tracking](https://github.com/xenano-labs/dinter/releases/download/v2.2.2/Seguimiento-Lotes.dint) · [source](lotes/manifest.json) | Filter inventory by status and compare batches. | v1 · 2.1.7 |
| [Process performance](https://github.com/xenano-labs/dinter/releases/download/v2.2.2/Rendimiento-Procesos.dint) · [source](rendimiento/manifest.json) | Compare duration measurements. | v1 · 2.1.7 |

Run `python scripts/build-examples.py` from the repository root to generate all eleven packages in `artifacts/examples`. The script validates each file through the official CLI and checks the interpreted manifest and each resource SHA-256 against tracked packages. The machine-readable catalogue lists the sources and download names used by CI. [JSON catalogue](catalog.json)
