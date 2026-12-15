# Short authoring test

Give the agent the Dinter skill and this request in a fresh conversation, without a reference document or the expected output.

> Créame un .dint para comparar plazos de entrega. Norte tarda 3 días, Sur 7 días y Este 5 días.

Run the same check on any agent's saved file. It opens the native package, then looks for all three correct numeric values, labels and units in one sortable, comparable table. The check is local and does not call a model.

```sh
dotnet run --project Tests/AgentChecks -c Release -- Examples/plazos/Plazos-de-entrega.dint
```

In the reader, check whether you can find the fastest option immediately. Compare Norte with Este, then with Sur. The differences are two and four days. Reopen offline. Record the model and version, request, first result, corrections and any loss of facts. CI checks the reference example, not the output of a live provider.
