namespace Documentos;

public sealed partial class ReaderSession
{
    // Private edits are session-only. They never enter reports, bookmarks or the document.
    private readonly Dictionary<string,(string Baseline,string Edited)> _letters=[];
    public sealed record ReviewDraft(string Text,string Changes,string Merged);
    public ReviewDraft Review(string id,string generated)
    {
        if(!_letters.TryGetValue(id,out var prior) || prior.Baseline==prior.Edited)
            return new(generated,"",generated);
        if(prior.Baseline==generated) return new(prior.Edited,"",prior.Edited);
        static string[] Lines(string s) => s.ReplaceLineEndings("\n").Split('\n');
        var old=Lines(prior.Baseline);
        var latest=Lines(generated);
        var removed=old.Except(latest).Where(l=>!string.IsNullOrWhiteSpace(l)).ToHashSet();
        var added=latest.Except(old).Where(l=>!string.IsNullOrWhiteSpace(l)).ToArray();
        // Keep edited lines. Only remove original lines when the author explicitly requests a merge.
        var edited=Lines(prior.Edited).Where(l=>!removed.Contains(l)).ToList();
        var positions=new Dictionary<string,int>();
        for(int i=0;i<edited.Count;i++) positions.TryAdd(edited[i],i);
        var pending=added.ToHashSet();
        var insertions=new Dictionary<int,List<string>>();
        int at=edited.Count;
        foreach(var line in latest.Reverse())
        {
            if(positions.TryGetValue(line,out var index) && !string.IsNullOrWhiteSpace(line)) at=index;
            else if(pending.Remove(line))
            {
                if(!insertions.TryGetValue(at,out var group)) insertions[at]=group=[];
                group.Add(line);
            }
        }
        var merged=new List<string>();
        for(int i=0;i<=edited.Count;i++)
        {
            if(insertions.TryGetValue(i,out var group)) merged.AddRange(group.AsEnumerable().Reverse());
            if(i<edited.Count) merged.Add(edited[i]);
        }
        return new(prior.Edited,UiText.Get("ReviewChange")+"\n"+string.Join("\n",
            removed.Select(l=>"− "+l).Concat(added.Select(l=>"+ "+l))),string.Join(Environment.NewLine,merged));
    }
    public void EditReview(string id,string generated,string text)
    {
        if(text==generated) _letters.Remove(id);
        else if(text.Length<=400000) _letters[id]=(generated,text);
    }
}
