# Dinter 3 examples

[Leer en español](README.es.md) · [Installers](../README.md#download-dinter-300-preview) · [SHA-256 checksums](https://github.com/xenano-labs/dinter/releases/download/v3.0.0/SHA256SUMS.txt)

Download a `.dint` file and open it offline with Dinter 3. Follow the source links to adapt the JSON manifests. The first four examples use v3 calculations and conditions.

| Example | Features | Format · minimum reader |
|---|---|---|
| [Courtyard lights](https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Cinema-en.dint) · [source](v3/Cinema-en.json) · [ES](https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Cinema-es.dint) · [source ES](v3/Cinema-es.json) | Try changing ticket sales, exploring the topic map and filtering costs. The filtered subtotal and overall balance have different scopes. | v3 · 3.0.0 |
| [Deliveries](https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Decision-en.dint) · [source](v3/Decision-en.json) · [ES](https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Decision-es.dint) · [source ES](v3/Decision-es.json) | Set 40 deliveries and a 3-day deadline to see two routes at 90 and 110 euros. | v3 · 3.0.0 |
| [Field equipment](https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Catalog-en.dint) · [source](v3/Catalog-en.json) · [ES](https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Catalog-es.dint) · [source ES](v3/Catalog-es.json) | Try 15 hours to see why no kit matches. | v3 · 3.0.0 |
| [Solar energy](https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Lesson-en.dint) · [source](ladera/Lesson-en.json) · [ES](https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Lesson-es.dint) · [source ES](ladera/Lesson-es.json) | Enter 36 to complete the exercise. | v3 · 3.0.0 |
| [Delivery times](https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Plazos-de-entrega.dint) · [source](plazos/manifest.json) | Compare delivery times across three options. | v2 · 2.2.0 |
| [Commissioning manual](https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Manual-Puesta-en-Marcha.dint) · [source](presentacion/manual.json) | Checklist, troubleshooting tabs and inline links | v2 · 2.2.0 |
| [Ribera projects dossier](https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Dossier-Ribera.dint) · [source](presentacion/dossier.json) | Synthetic portfolio, filterable table, area metric and cost chart | v2 · 2.2.0 |
| [Visual energy report](https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Informe-Energia.dint) · [source](presentacion/informe.json) | Positive and negative bars, zero, missing data and an empty chart | v2 · 2.2.0 |
| [Ladera Solar EN](https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Ladera-Solar.en.dint) · [source EN](ladera-en/manifest.json) · [ES](https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Ladera-Solar.es.dint) · [source ES](ladera/manifest.json) | Filters, MWh totals, image, audio and video | v1 · 2.1.7 |
| [North Marea EN](https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Marea-Norte.en.dint) · [source EN](marea/en/manifest.json) · [ES](https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Marea-Norte.es.dint) · [source ES](marea/es/manifest.json) | 27 coverage records, filters and record comparison | v1 · 2.1.7 |
| [Interactive fields EN](https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Inputs.en.dint) · [source EN](inputs/manifest.en.json) · [ES](https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Inputs.es.dint) · [source ES](inputs/manifest.es.json) | Input fields, filters and typed data | v1 · 2.1.7 |
| [Batch tracking](https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Seguimiento-Lotes.dint) · [source](lotes/manifest.json) | Filter inventory by status and compare batches. | v1 · 2.1.7 |
| [Process performance](https://github.com/xenano-labs/dinter/releases/download/v3.0.0/Rendimiento-Procesos.dint) · [source](rendimiento/manifest.json) | Compare duration measurements. | v1 · 2.1.7 |

Run `python scripts/build-examples.py` from the repository root to generate all 20 packages in `artifacts/examples`. The script validates each file through the official CLI and checks the interpreted manifest and each resource SHA-256 against tracked packages. The machine-readable catalogue lists the sources and download names used by CI. [JSON catalogue](catalog.json)
