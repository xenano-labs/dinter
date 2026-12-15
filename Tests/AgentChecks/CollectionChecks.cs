using System.Text.Json;
using Documentos;

internal static class CollectionChecks
{
    public static int Run(string directory)
    {
        foreach (var language in new[] { "es", "en" })
        foreach (var title in new[] { "Passenger", "Solar", "Kitchen", "Machine", "Habitat", "Insurance" })
        {
            var file = $"{title}-{language}.dint";
            var doc = Package.Open(Path.Combine(directory, file)).Definition;
            var reader = new ReaderSession(doc);
            var blocks = doc.AllBlocks().Where(b => b.Id != null).ToDictionary(b => b.Id!);
            void Check(bool ok, string action)
            {
                if (!ok) throw new InvalidDataException($"{file}: {action}");
            }
            void Number(string rule, decimal expected) =>
                Check(reader.Calculate(rule).Value is decimal x && x == expected, $"{rule} expected {expected}");
            void Pick(string id, int choice) => reader.Choose(blocks[id], choice);
            bool Shown(string id) => reader.Shown(blocks[id]);
            string Text(string id) => reader.Resolve(blocks[id]).Text!;
            foreach (var issue in PublicationReview.Issues(doc)) Check(false, issue);

            switch (title)
            {
                case "Passenger":
                    foreach (var coat in new[] { false, true })
                    foreach (var ledger in new[] { false, true })
                    for (int choice = 0; choice < 2; choice++)
                    {
                        reader.SetValue("coat", coat ? "true" : "false");
                        reader.SetValue("ledger", ledger ? "true" : "false");
                        Pick("choice", choice);
                        var expected = choice == 0 ? "a" : coat && ledger ? "b" : "c";
                        Check(new[] { "a", "b", "c" }.Where(Shown).SequenceEqual([expected]), $"ending {expected}");
                    }
                    break;
                case "Solar":
                    Number("seconds", 500);
                    Number("minutes", 8.3m);
                    reader.SetValue("distance", "1440");
                    Number("minutes", 80);
                    Number("points", 0);
                    Pick("q0", 2);
                    Pick("q1", 1);
                    Pick("q2", 3);
                    Number("points", 3);
                    Check(Shown("finish"), "completed quiz");
                    Pick("q1", 0);
                    Number("points", 2);
                    Check(!Shown("finish"), "revised answer");
                    break;
                case "Kitchen":
                    Number("oranges", 8);
                    reader.SetValue("people", "6");
                    Number("oranges", 12);
                    for (int menu = 0; menu < 3; menu++)
                    {
                        Pick("menu", menu);
                        var list = $"list{menu}";
                        Check(new[] { "list0", "list1", "list2" }.Where(Shown).SequenceEqual([list]), list);
                        Check(!string.IsNullOrWhiteSpace(Text(list)), $"shopping list {menu}");
                        if (menu != 0) Number("oranges", 6);
                    }
                    Number("yogurt", 750);
                    for (int i = 0; i < 3; i++) reader.SetValue($"cream{i}", "true");
                    Number("creamcount", 3);
                    Number("saladcount", 0);
                    break;
                case "Machine":
                    var explanations = new HashSet<string>();
                    for (int i = 0; i < 3; i++)
                    {
                        Pick("part", i);
                        explanations.Add(Text("piece"));
                    }
                    Check(explanations.Count == 3, "three different parts");
                    for (int i = 0; i < 4; i++)
                    {
                        Check(!Shown("ready"), "incomplete checklist");
                        reader.SetValue($"step{i}", "true");
                    }
                    Check(Shown("ready"), "complete checklist");
                    Pick("fault", 1);
                    Pick("response", 1);
                    Check(Shown("again") && !Shown("good"), "retry");
                    Pick("response", 2);
                    Check(!Shown("again") && Shown("good"), "solved");
                    break;
                case "Habitat":
                    Number("total", 1020);
                    reader.SetValue("seats", "3");
                    Pick("fabric", 2);
                    reader.SetValue("carry", "true");
                    Number("total", 1695);
                    Number("width", 260);
                    var advice = Text("fit");
                    reader.SetValue("space", "260");
                    Check(advice != Text("fit"), "exact fit");
                    break;
                case "Insurance":
                    var schedule = blocks["plan"];
                    Check(reader.Visible(schedule)[0].Value("dias").GetInt32() == 61, "initial schedule");
                    reader.SetValue("finPrevisto", "2028-04-15");
                    Check(reader.Visible(schedule)[0].Value("dias").GetInt32() == 15, "revised schedule");
                    for (int cause = 0; cause < 9; cause++)
                    {
                        Pick("causa", cause);
                        foreach (var loss in new[] { 50000, 60000, 60001, 100000, 500000 })
                        {
                            reader.SetValue("cantidad", loss.ToString());
                            var rows = reader.Visible(blocks["coste"]);
                            Check(rows.Count == 4, "four quotes");
                            foreach (var row in rows)
                            {
                                bool covered = row.Value("modo").GetString() == "calculable" &&
                                    loss <= row.Value("limit").GetDecimal();
                                var value = row.Value("importe");
                                if (!covered)
                                    Check(value.ValueKind == JsonValueKind.Undefined, "no estimate outside cover");
                                else
                                    Check(value.GetDecimal() == Math.Min(loss, Math.Max(row.Value("base").GetDecimal(),
                                        loss * row.Value("tasa").GetDecimal() / 100)), $"estimate {cause} / {loss}");
                            }
                        }
                    }
                    break;
            }
            Console.WriteLine($"OK {file}");
        }
        return 0;
    }
}
