# Short authoring test

Use a fresh conversation with the Dinter skill. This test requests specific interactions because it checks those exact controls. For an open brief, judge the result against the user’s purpose instead.

> Créame un .dint para comparar plazos de entrega. Norte tarda 3 días, Sur 7 días y Este 5 días. Quiero una tabla donde pueda ordenar los plazos y comparar las filas lado a lado.

Run the same check on any agent's saved file. It opens the native package, then looks for all three correct numeric values, labels and units in one sortable, comparable table. The check is local and does not call a model.

```sh
dotnet run --project Tests/AgentChecks -c Release -- Examples/plazos/Plazos-de-entrega.dint
```

In the reader, check whether you can find the fastest option immediately. Compare Norte with Este, then with Sur. The differences are two and four days. Reopen offline. Record the model and version, request, first result, corrections and any loss of facts. CI checks the reference example. Live provider evaluation is opt-in.

## Skill compatibility

Three fresh Codex CLI sessions each delivered a valid native file and a matching single-file ZIP. We tested an open brief, a story with an exact opening and no choices, and a two-room exhibit with specific media. A separate local editor test with Ollama passed two of four tasks. The installation checks for OpenCode, Claude Code, OpenClaw and Hermes Agent do not exercise those agents. [Detailed results in Spanish](Skills.es.md).

To check downloads locally, build the CLI and run these commands from the repository root with Python 3.10+, Brotli and jsonschema.

```sh
dotnet build Tool -c Release
python Skills/build.py --check
python Tests/SdkConsumer/skills.py Skills
```

## Local provider benchmark

From the repository root, use a running loopback Ollama endpoint, an installed model and a fresh output directory. Substitute the endpoint and model as needed.

```sh
dotnet run --project Tests/AgentChecks -c Release -- --local http://127.0.0.1:11434 lfm3-omni:latest artifacts/session 30 3
```

[ProviderBench.cs](ProviderBench.cs) lists the prompts. The last numbers select the first N tasks and the number of repetitions. Append a comma-separated subset such as `1,22,26` for diagnosis. Each case gets a fresh editor, a 90-second limit, synthetic data and repository samples only. The command saves proposals as native files, reopens them, checks undo and writes JSON lines with latency and status. Errors produce a nonzero exit code. Keep the saved files for manual review.

Automatic checks include delivery quantities, secondary values, warnings, filters, checklists, units and recalculation, linked media, inert links and the exact expected document for each single edit. See the [acceptance protocol in Spanish](Acceptance.es.md). Passing shows technical validity. To measure usefulness, have two independent reviewers score fidelity, utility, clarity and correction effort without seeing the model name. Compare each package to its original brief and media. Record invented facts, missing units, first-pass success and success after one correction separately. Never replace a failed attempt with a successful rerun.
