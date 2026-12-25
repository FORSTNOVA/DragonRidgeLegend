using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DragonRidge;

public record Catalog(Dictionary<string,string> Chinese, Dictionary<string,string> English, string[] Changed);
public record GlossaryEntry(string Key, string Section, string Chinese, string? English, bool Changed);

public sealed class GlossaryIndex
{
    public static readonly string[] Groups = ["全部", "人物", "地域", "装备", "战技", "故事", "规则", "模组"];
    private readonly GlossaryEntry[] _items;

    public GlossaryIndex(Catalog catalog)
    {
        var edits = catalog.Changed.ToHashSet(StringComparer.Ordinal);
        _items = catalog.Chinese.Select(pair =>
        {
            string key = pair.Key;
            string section = key.Split('_',2)[0] switch
            {
                "hero" or "npc" or "title" => Groups[1],
                "zone" or "pool" or "inn" or "shop" => Groups[2],
                "weapon" or "armor" or "consumable" => Groups[3],
                "special" or "skill" or "passive" or "enemy" => Groups[4],
                "story" or "scenario" or "narrative" or "choice" or "dialogue" or "cinematic" or "quest" or "event" => Groups[5],
                "game" or "param" or "achieve" => Groups[6],
                _ => Groups[7]
            };
            return new GlossaryEntry(key, section, Plain(pair.Value),
                catalog.English.TryGetValue(key, out var en) ? Plain(en) : null, edits.Contains(key));
        }).OrderByDescending(x => x.Changed).ThenBy(x => x.Key, StringComparer.Ordinal).ToArray();
    }

    internal static string Plain(string text)
    {
        var lines = Regex.Replace(text, @"<br\s*/?>", "\n", RegexOptions.IgnoreCase | RegexOptions.NonBacktracking);
        return Regex.Replace(lines, "<[^>]+>", "", RegexOptions.NonBacktracking);
    }

    public GlossaryEntry[] Find(int group, string query)
    {
        string term = query.Trim();
        bool Match(string value) => value.Contains(term, StringComparison.OrdinalIgnoreCase);
        return _items.Where(row => (group == 0 || (group == 7 ? row.Changed : row.Section == Groups[group])) &&
            (Match(row.Key) || Match(row.Chinese) || row.English != null && Match(row.English))).ToArray();
    }
}
