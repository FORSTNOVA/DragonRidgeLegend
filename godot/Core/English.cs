using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace DragonRidge;

// Keep campaign data, event history and identifiers language-neutral at the save boundary.
// Entries with numbered slots also translate messages written by older versions.
public sealed class EnglishBook
{
    private static readonly Regex Slot=new(@"\{(\d+)(:n)?\}",RegexOptions.NonBacktracking);
    private static readonly Regex Han=new(@"[\u3400-\u9fff]",RegexOptions.NonBacktracking);
    private readonly Dictionary<string,string> _terms=new(StringComparer.Ordinal);
    private readonly Dictionary<string,List<string>> _byLead=new(StringComparer.Ordinal);
    private readonly List<Rule> _rules=[];
    private readonly Dictionary<string,string> _cache=new(StringComparer.Ordinal);
    private readonly HashSet<string> _authored=[];
    private sealed record Rule(string Anchor,Regex Match,string Template,bool FreeStart,int Specificity);

    public int NativeEntries=>_authored.Count;
    public static bool HasChinese(string value)=>Han.IsMatch(value);

    public EnglishBook(string source)
    {
        var entries=Documents.Read<Dictionary<string,string>>(source);
        // Logs join complete sentences, status clauses and spaced labels.
        // Register a stand-alone spelling for the fragments the game appends.
        foreach (var (key,value) in entries.ToArray())
        {
            if (key.StartsWith('，') || key.StartsWith('。'))
                entries.TryAdd(key[1..], value.TrimStart('.',',',' '));
            if (key.Trim()!=key) entries.TryAdd(key.Trim(),value);
        }
        foreach (var (key,value) in entries)
        {
            if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(value) || Han.IsMatch(value))
                throw new InvalidDataException($"Invalid English translation for {key}.");
            var slots=Slot.Matches(key);
            var fields=Slot.Matches(value);
            if (key.Contains('\0') ||
                slots.Where((m,i)=>m.Groups[1].Value!=i.ToString(CultureInfo.InvariantCulture)).Any() ||
                fields.Any(m=>m.Groups[2].Success) || fields.Count!=slots.Count ||
                !slots.Select(m=>m.Groups[1].Value).ToHashSet().SetEquals(fields.Select(m=>m.Groups[1].Value)))
                throw new InvalidDataException($"Unmatched English placeholders for {key}.");
            if (slots.Count==0)
            {
                _terms.Add(key,value);
                continue;
            }
            var parts=Slot.Replace(key,"\0").Split('\0');
            string anchor=parts.Select(t=>t.Trim()).OrderByDescending(t=>t.Length).First();
            if (string.IsNullOrWhiteSpace(anchor))
                throw new InvalidDataException($"Missing literal in English template {key}.");
            // Numeric fields cannot consume subsequent clauses in a combat log.
            var pattern=new StringBuilder(@"\A");
            for (int i=0;i<slots.Count;i++)
            {
                pattern.Append(Regex.Escape(parts[i]));
                pattern.Append(slots[i].Groups[2].Success ? @"([+\-]?\d+(?:[.,]\d+)?%?)" : "(.+?)");
            }
            pattern.Append(Regex.Escape(parts[^1])).Append(@"\z");
            _rules.Add(new(anchor,new Regex(pattern.ToString(),RegexOptions.Singleline|RegexOptions.NonBacktracking),
                value,key.StartsWith("{0}",StringComparison.Ordinal),key.Length-slots.Sum(slot=>slot.Length)));
        }
        // A phrase with a fixed prefix or a numeric slot takes priority over
        // open-ended log fragments such as "{0}持续 {1:n} 回合".
        _rules.Sort((a,b)=>a.FreeStart==b.FreeStart
            ? b.Specificity.CompareTo(a.Specificity) : a.FreeStart.CompareTo(b.FreeStart));
        Index();
    }

    public Catalog Bind(Catalog catalog)
    {
        var changed=catalog.Changed.ToHashSet();
        var translated=new Dictionary<string,string>(catalog.English);
        foreach (var (key,cn) in catalog.Chinese)
        {
            if (changed.Contains(key))
            {
                if (translated.TryGetValue(key,out string? line))
                    Register(cn,line);
                else
                {
                    _authored.Add(key);
                    _terms[cn]=cn;
                    string plain=GlossaryIndex.Plain(cn);
                    _terms[plain]=plain;
                    foreach (string page in Mods.Passages(cn)) _terms[page]=page;
                }
            }
            else if (!translated.ContainsKey(key))
            {
                string translation=Show(cn);
                if (HasChinese(translation))
                    throw new InvalidDataException($"Missing English glossary entry {key}.");
                translated.Add(key,translation);
            }
        }
        Index();
        return catalog with {English=translated};
    }

    private void Register(string source,string value)
    {
        _terms[source]=value;
        string plain=GlossaryIndex.Plain(source), english=GlossaryIndex.Plain(value);
        _terms[plain]=english;
        var pages=Mods.Passages(source);
        var parts=english.Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
        // English pages must keep the same choice, action, and save cursor boundaries.
        if (pages.Length!=parts.Length)
        {
            string line=string.Join(' ',parts);
            parts=new string[pages.Length];
            for (int i=0;i<parts.Length-1;i++)
            {
                int cut=line.Length/(parts.Length-i);
                int space=line.IndexOf(' ',cut);
                if (space<1 || line.Length-space<parts.Length-i)
                    throw new InvalidDataException($"Supply {pages.Length} English dialogue pages separated by <br> for {source}.");
                parts[i]=line[..space];
                line=line[(space+1)..];
            }
            parts[^1]=line;
        }
        for (int i=0;i<pages.Length;i++) _terms[pages[i]]=parts[i];
    }

    private void Index()
    {
        _cache.Clear();
        _byLead.Clear();
        foreach (string key in _terms.Keys.OrderByDescending(s=>s.Length))
        {
            string first=key[..1];
            if (!_byLead.TryGetValue(first,out var list)) _byLead.Add(first,list=[]);
            list.Add(key);
        }
    }

    public string Show(string text)
    {
        if (_terms.TryGetValue(text,out var exact)) return exact;
        if (!Han.IsMatch(text)) return text;
        if (_cache.TryGetValue(text,out var saved)) return saved;
        var result=Render(text,0);
        if (_cache.Count>=4096) _cache.Clear();
        _cache.Add(text,result);
        return result;
    }

    private static readonly (string Separator,string Join)[] Separators =
        [(" / "," / "),("    ","    "),("  ·  ","  ·  "),(" · "," · "),("。",". "),("，",", ")];

    private string Render(string text,int depth)
    {
        if (_terms.TryGetValue(text,out string? exact)) return exact;
        if (!Han.IsMatch(text)) return text;
        if (depth>32) throw new InvalidDataException($"Translation nesting exceeds 32 levels in {text}.");
        foreach (var rule in _rules)
        {
            if (!text.Contains(rule.Anchor,StringComparison.Ordinal)) continue;
            var m=rule.Match.Match(text);
            if (!m.Success) continue;
            string Fill(Match token)
            {
                int n=int.Parse(token.Groups[1].Value,CultureInfo.InvariantCulture);
                return Render(m.Groups[n+1].Value,depth+1);
            }
            return Slot.Replace(rule.Template,Fill);
        }
        // Keep literal dialogue and complete templates above intact. For
        // composed messages, translate each independently formatted part.
        if (text.Contains('\n'))
            return string.Join('\n',text.Split('\n').Select(part=>Render(part,depth+1)));
        foreach (var (separator,join) in Separators)
        {
            if (!text.Contains(separator,StringComparison.Ordinal)) continue;
            if (separator=="。" && text.EndsWith('。'))
                return Render(text[..^1],depth+1).TrimEnd()+".";
            return string.Join(join,text.Split(separator,StringSplitOptions.TrimEntries)
                .Select(part=>Render(part,depth+1)));
        }
        var result=new StringBuilder();
        for (int i=0;i<text.Length;)
        {
            string? match=null;
            if (_byLead.TryGetValue(text.Substring(i,1),out var names))
                foreach (string name in names)
                    if (text.AsSpan(i).StartsWith(name,StringComparison.Ordinal))
                    {
                        match=name;
                        break;
                    }
            if (match!=null)
            {
                string translation=_terms[match];
                if (result.Length>0 && char.IsAsciiLetterOrDigit(result[^1]) && char.IsAsciiLetterOrDigit(translation[0]))
                    result.Append(' ');
                result.Append(translation);
                i+=match.Length;
            }
            else result.Append(text[i++] switch
            {
                '，'=>", ", '。'=>". ", '：'=>" ", '！'=>"! ", '？'=>"? ", '、'=>", ", '「'=>"“", '」'=>"”",
                '（'=>"(", '）'=>")", '％'=>"%", '＋'=>"+", '－'=>"-", var c=>c.ToString()
            });
        }
        return result.ToString().TrimEnd();
    }
}
