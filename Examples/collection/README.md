# Six publications to explore in Dinter 3

[Leer en español](README.es.md) · [Downloads and sources](../README.md) · [Install Dinter](../../README.md#download-dinter-300-preview)

Use these prompts to start your own documents. To adapt a publication, open the file in the editor or use its JSON manifest with the accompanying resources. An agent can help revise the content. Readers only need Dinter and the file.

## [The Last Passenger at 23:17](Passenger-en.json)

> Write a short mystery set in a train station. Let the clues the reader finds change the ending.

Listen to the station. Search the suitcase and the departures ledger. Mark both clues, leave the suitcase and run for the train. Go back and unmark a clue. The same choice now has a different consequence. Signing leads to a third ending.

**How it works.** Two checkboxes and a decision control three mutually exclusive passages. The soundscape has a written description. Readers record discoveries themselves and can skip to the ending from the contents. For a longer story we would test session memory for visited scenes and let authors hide endings in the contents. Restarting the story should clear all clues.

## [Journey through the Solar System](Solar-en.json)

> Prepare a 45-minute lesson about the planets. Let students experiment with light travel time and check what they have learned.

Explore the eight planets. Change the distance from 150 to 1440 million kilometres. The approximate time changes from 8.3 to 80 minutes. Answer all three questions correctly and then change one answer.

**How it works.** The experiment uses a rounded speed of 300,000 km/s. The quiz recalculates the score and explains each answer. It is designed for practice. To distinguish an initial attempt from corrections we would test an explicit local submission action. Students should be able to review two attempts separately without sending data anywhere.

The illustrations are artistic interpretations. Optional NASA readings on [the solar system](https://science.nasa.gov/solar-system/facts/), [Earth](https://science.nasa.gov/earth/facts/), [Mars](https://science.nasa.gov/mars/facts/) and [Saturn](https://science.nasa.gov/saturn/facts/) require a connection. The activity works offline.

## [My grandmother’s kitchen](Kitchen-en.json)

> Turn these two recipes into a family cookbook. Sometimes there are four of us and sometimes twelve. I want one shopping list.

Choose six guests and both dishes. The list combines the twelve oranges. Choose just the salad. Six oranges remain and the yogurt disappears. Save the list and check off the steps of each recipe independently.

**How it works.** Quantities depend on party size. Each menu activates a separate shopping list template. More dishes multiply the combinations. A list grouped by ingredient and unit would allow a third dish without writing out every combination. The test would add grams together and keep millilitres on a separate line.

## [Inside the machine](Machine-en.json)

> Show me how a paper strip music box works and guide me if the strip moves silently.

Select A, B and C beside the drawing. Complete the four steps, listen to the tune and try troubleshooting. Indicate whether the problem persists or has been solved. Reset the answer to the untested option before changing symptoms.

**How it works.** A selector explains each part of the drawing. Controls guide the diagnosis of this fictional machine. The diagram is a static image. We would test selectable regions with equivalent keyboard access and reset the answer when the symptom changes. Tapping B and selecting B from the list should show the same explanation.

## [Habitar · Duna collection](Habitat-en.json)

> Design a modular sofa catalogue. I want to know whether it fits my room and what it costs with my choice of fabric and delivery.

Try three seats, natural linen and delivery. The fictional price comes to €1695. A 220 cm space is 40 cm too narrow. At 260 cm the width fits exactly. Save the enquiry to send yourself.

**How it works.** Width, price and the draft enquiry change together. The photo always shows two seats in clay. To preview variants we would test binding an image and its description to the fabric and size. Both should change together, even offline.

## [Lumina Heights](../insurance/Insurance-en.json)

> Help me compare four construction insurance quotes. What happens if there is water damage or construction finishes late?

Enter **50000** without separators and select water damage. Compare deductibles. In Schedule change the expected completion date to April 15, 2028. Zenvora now falls 15 days short instead of 61. Prepare a draft enquiry with your outstanding questions.

**How it works.** Tables separate terms, limits and calculations. The simulation leaves the deductible unestimated above a coverage limit. All data is fictional. To avoid errors when pasting numbers, we would preview the interpreted amount and ask for clarification when ambiguous. An entry such as “50,000” should never silently change scale.

## How to verify the results

From the repository root with Git history available, run

```sh
python scripts/build-examples.py --output artifacts/examples
dotnet run --project Tests/AgentChecks -c Release -- --collection artifacts/examples
python scripts/release-assets.py output output/release --check-links
```

The first check rebuilds the catalogue and verifies the resources. The second runs the interactions in both languages with the reader engine. The third checks downloads against the referenced Git revisions and SHA-256 digests.

An agent prepared and reviewed these publications over several passes. To assess creation from a short prompt, start a fresh conversation with a connected provider, supply only the request and necessary material, then repeat the reading tasks without showing the agent the solution. Record elapsed time, clarifications and manual corrections. The proposed improvements above await that evaluation.
