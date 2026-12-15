using System.Text;
namespace Documentos;

public sealed partial class ReaderSession
{
    public string SelectionText()
    {
        var result=new StringBuilder(document.Title).AppendLine();
        bool found=false;
        foreach (var page in document.Pages)
        {
            void Walk(Block[] blocks)
            {
                foreach (var b in blocks)
                {
                    if (!Shown(b)) continue;
                    if (b.Type=="table" && b.Compare && Selected(b) is {Count:>0} rows)
                    {
                        found=true;
                        result.AppendLine().AppendLine(page.Title+" · "+b.Title);
                        var fields=Columns(b).Concat(DetailFields(b)).DistinctBy(f=>f.Id).ToArray();
                        foreach (var row in rows)
                        {
                            foreach (var f in fields)
                            {
                                result.AppendLine(f.Label+" · "+Display(row.Value(f.Id),f));
                                Contract.Need(result.Length<=2000000,UiText.Get("LiveTooMany"));
                            }
                            result.AppendLine();
                        }
                    }
                    if (b.Blocks!=null) Walk(b.Blocks);
                }
            }
            Walk(page.Blocks);
        }
        Contract.Need(found,UiText.Get("LiveNoRows"));
        return result.ToString();
    }

    public static byte[] PrintPdf(string reviewed)
    {
        Contract.Need(!string.IsNullOrWhiteSpace(reviewed) && reviewed.Length<=400000,UiText.Get("LiveLimit"));
        // The portable printer has a deliberately bounded font repertoire.
        string text=reviewed.ReplaceLineEndings("\n").Normalize().Replace('\u202f',' ')
            .Replace("≥",">=").Replace("≤","<=").Replace("→","->").Replace('−','-').Replace('✓','+').Replace('✕','x');
        Contract.Need(text.All(c=>c is '\n' or '\t' || !char.IsControl(c)),UiText.Get("LiveLimit"));
        var pages=new List<List<string>> { new() };
        List<string>? heading=null;
        foreach (var raw in text.Split('\n'))
        {
            bool tabular=raw.Contains('\t');
            if(!tabular) heading=null;
            string paragraph=raw.Replace("\t"," · ");
            var lines=new List<string>();
            int pos=0;
            do
            {
                int count=Math.Min(86,paragraph.Length-pos);
                if (pos+count<paragraph.Length)
                {
                    int split=paragraph.LastIndexOf(' ',pos+count-1,count);
                    if (split>pos) count=split-pos+1;
                }
                lines.Add(paragraph.Substring(pos,count).TrimEnd());
                pos+=count;
            } while (pos<paragraph.Length);
            if(lines.Count<=48 && pages[^1].Count+lines.Count>48)
            {
                pages.Add([]);
                if(heading!=null && heading.Count+lines.Count<=48) pages[^1].AddRange(heading);
            }
            if(tabular && heading==null && lines.Count<=8) heading=lines;
            foreach (string line in lines)
            {
                if (pages[^1].Count>=48) pages.Add([]);
                Contract.Need(pages.Count<=120,UiText.Get("LiveLimit"));
                pages[^1].Add(line);
            }
        }
        try
        {
            // Fixed PDF objects and hex strings keep all user text inside WinAnsi text operands.
            var latin=CodePagesEncodingProvider.Instance.GetEncoding(1252,EncoderFallback.ExceptionFallback,DecoderFallback.ExceptionFallback)!;
            string Hex(string value)=>Convert.ToHexString(latin.GetBytes(value));
            using var output=new MemoryStream();
            var offsets=new List<long>();
            void Write(string data) => output.Write(Encoding.ASCII.GetBytes(data));
            void Obj(string body)
            {
                offsets.Add(output.Position);
                Write($"{offsets.Count} 0 obj\n{body}\nendobj\n");
            }
            Write("%PDF-1.4\n");
            Obj("<< /Type /Catalog /Pages 2 0 R >>");
            var kids=string.Join(" ",Enumerable.Range(0,pages.Count).Select(i=>$"{5+i*2} 0 R"));
            Obj($"<< /Type /Pages /Count {pages.Count} /Kids [{kids}] >>");
            Obj("<< /Type /Font /Subtype /Type1 /BaseFont /Courier /Encoding /WinAnsiEncoding >>");
            Obj("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>");
            string date=DateTime.Today.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
            for (int i=0;i<pages.Count;i++)
            {
                Obj($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents {6+2*i} 0 R >>");
                var content=new StringBuilder("0.07 0.25 0.23 rg\n0.12 0.42 0.36 RG\n");
                content.Append("BT /F2 14 Tf 44 793 Td (DINTER) Tj ET\n");
                content.Append($"BT /F1 10 Tf 488 794 Td ({date}) Tj ET\n44 780 m 550 780 l S\n");
                int y=756;
                foreach (string line in pages[i])
                {
                    if (line.Length!=0) content.Append($"BT /F1 9.5 Tf 44 {y} Td <{Hex(line)}> Tj ET\n");
                    y-=14;
                }
                content.Append($"44 62 m 550 62 l S\nBT /F2 10 Tf 475 42 Td ({i+1} / {pages.Count}) Tj ET\n");
                Obj($"<< /Length {content.Length} >>\nstream\n{content}endstream");
            }
            long start=output.Position;
            Write($"xref\n0 {offsets.Count+1}\n0000000000 65535 f \n");
            foreach(long offset in offsets) Write($"{offset:D10} 00000 n \n");
            Write($"trailer\n<< /Size {offsets.Count+1} /Root 1 0 R >>\nstartxref\n{start}\n%%EOF\n");
            return output.ToArray();
        }
        catch (EncoderFallbackException ex) { throw new InvalidDataException(UiText.Get("LiveLimit"),ex); }
    }
}
