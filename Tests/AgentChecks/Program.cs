using Documentos;

if (args is ["--collection", var directory]) return CollectionChecks.Run(directory);
if (args.FirstOrDefault()=="--local") return await ProviderBench.Run(args);
if (args.Length != 1)
{
    Console.Error.WriteLine("AgentChecks <file.dint> | --collection <directory>");
    return 2;
}

var doc = Package.Open(args[0]).Definition;
var expected = new Dictionary<string, int> { ["Norte"] = 3, ["Sur"] = 7, ["Este"] = 5 };
bool correct = doc.AllBlocks().Any(block =>
{
    if (block.Type != "table" || !block.Sort || !block.Compare) return false;
    var data = doc.Datasets[block.Dataset!];
    bool Visible(Field f) => block.Columns is null || block.Columns.Contains(f.Id);
    return data.Rows.Length == expected.Count && data.Fields.Any(label => Visible(label) && label.Type == "text" &&
        data.Fields.Any(days => Visible(days) && days.Type == "number" && days.Unit == "días" &&
            expected.All(pair => data.Rows.Any(row =>
                row.TryGetValue(label.Id, out var name) && name.ToString().Trim() == pair.Key &&
                row.TryGetValue(days.Id, out var value) && value.ValueKind == System.Text.Json.JsonValueKind.Number &&
                value.TryGetDecimal(out var number) && number == pair.Value))));
});
var reader = new ReaderSession(doc);
foreach (var block in doc.AllBlocks().Where(b=>b.Type=="text"))
{
    string text=reader.Resolve(block).Text!;
    foreach (var (name,days) in expected)
        foreach (System.Text.RegularExpressions.Match claim in System.Text.RegularExpressions.Regex.Matches(text,
            $@"\b{name}\s+(?:entrega\s+en\s+|tarda\s+|en\s+)?(\d+)\s+días?\b(?:\s+(menos|más)\s+que\s+(Norte|Sur|Este)\b)?",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase))
        {
            int target = days;
            if (claim.Groups[2].Success)
            {
                int other = expected.Single(pair => pair.Key.Equals(claim.Groups[3].Value, StringComparison.OrdinalIgnoreCase)).Value;
                target = claim.Groups[2].Value.Equals("menos", StringComparison.OrdinalIgnoreCase) ? other - days : days - other;
            }
            if (!int.TryParse(claim.Groups[1].Value,out int count) || count!=target)
            {
                Console.Error.WriteLine($"Contradictory claim: {claim.Value}");
                correct=false;
            }
        }
}
Console.WriteLine($"{args[0]} · valid package · correct interactive rows = {correct}");
return correct ? 0 : 1;
