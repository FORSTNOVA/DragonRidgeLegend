using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void ArtButton()
    {
        if (_data.Extra.Arts.Count == 0) return;
        Btn("CustomArts", "模组战技  X", 414, 130, 198, 51, () => ArtView(0), false, 18, true, Key.X);
    }

    private void ArtView(int page)
    {
        Modal("CustomArts", 1140, 680);

        const int pageSize = 4;
        var arts = _game.ModArts;
        int pages = (arts.Length + pageSize - 1) / pageSize;
        int current = page;
        int start = current * pageSize;
        int count = Math.Min(pageSize, arts.Length - start);

        Type("模组战技", 190, 94, 380, 48, 34, Cream, H.Left, true);
        Type($"能量 {_game.Battle.Energy} / {_game.Rules.EnergyMax}", 860, 102, 390, 36, 22, Mint, H.Right, true);
        Line(190, 152, 1060);

        Key[] keys = [Key.Key1, Key.Key2, Key.Key3, Key.Key4];

        for (int i = 0; i < count; i++)
        {
            var art = arts[start + i];
            string category = ArtCategory(art.Category);
            string target = ArtTarget(art.Target);
            bool isPassive = art.Category == "passive";
            string state = _game.ArtState(art);
            bool enabled = !isPassive && state.Length == 0;
            string statusText = enabled ? "可施放" : state;
            List<string> metaParts = ArtMetaParts(art, isPassive);
            string meta = string.Join("  ·  ", metaParts.Select(Localize));

            float y = 168 + i * 122;
            Key[] shortcuts = isPassive ? [] : [keys[i]];
            var button = Btn($"Cast{art.Key}", "", 190, y, 1060, 110,
                () => { Combat(); TakeTurn(Move.Custom, art.Key); }, enabled, 20, enabled, shortcuts);
            button.TooltipText = ArtTooltip(art, category, target, meta, statusText);

            var inside = Surface(button, 0, 0, 1060, 110);
            Color titleColor = isPassive ? Lilac : (enabled ? Cream : Fog);
            Color tagColor = isPassive ? Lilac : (enabled ? Amber : Fog);
            Color statusColor = enabled ? Mint : (isPassive ? Lilac : Amber);
            Color descColor = enabled || isPassive ? Cream : Fog;

            string title = isPassive ? art.Name : $"{i + 1}   {art.Name}";
            Type(title, 18, 10, 440, 34, 22, titleColor, H.Left, true, false, inside);
            Type($"{category}  ·  {target}", 468, 14, 290, 28, 16, tagColor, H.Left, false, false, inside);
            Type(statusText, 768, 12, 274, 30, 16, statusColor, H.Right, enabled, false, inside);

            Type(art.Description, 18, 46, 730, 56, 16, descColor, H.Left, false, true, inside);
            if (meta.Length > 0)
                Type(meta, 764, 46, 278, 56, 15, enabled ? Amber : Fog, H.Right, false, true, inside);
        }

        Line(190, 656, 1060);
        Btn("ArtPrev", "上一页", 190, 670, 150, 50, () => ArtView(current - 1), false, 18, current > 0, Key.Left);
        Center($"第 {current + 1} / {pages} 页", 352, 678, 160, 34, 18, Fog, true);
        Btn("ArtNext", "下一页", 524, 670, 150, 50, () => ArtView(current + 1), false, 18, current + 1 < pages, Key.Right);
        Type("按 1 - 4 施放  ·  左右键翻页", 690, 680, 340, 30, 15, Fog, H.Right);
        Btn("Back", "返回  [Esc]", 1050, 670, 200, 50, Techniques, false, 18, true, Key.Escape);
    }

    private static string ArtCategory(string category) => category switch
    {
        "active" => "主动",
        "ultimate" => "奥义",
        "upgrade" => "强化",
        "passive" => "被动",
        _ => throw new InvalidOperationException($"Unknown mod art category: {category}")
    };

    private static string ArtTarget(string target) => target switch
    {
        "melee" => "近战前排",
        "ranged" => "远程单体",
        "pierce" => "穿透前后排",
        "magic" => "法术单体",
        "aoe" => "敌方全体",
        "self" => "自身",
        _ => throw new InvalidOperationException($"Unknown mod art target: {target}")
    };

    private static List<string> ArtMetaParts(ModArt art, bool isPassive)
    {
        List<string> parts = [];
        if (!isPassive)
        {
            parts.Add(art.Cost > 0 ? $"耗能 {art.Cost}" : "无耗能");
            if (art.Cooldown > 0) parts.Add($"冷却 {art.Cooldown} 回合");
            if (art.Once) parts.Add("每战一次");
        }
        if (!art.StoryOnly && art.Level > 1) parts.Add($"需 {art.Level} 级");
        return parts;
    }

    private string ArtTooltip(ModArt art, string category, string target, string meta, string statusText)
    {
        List<string> lines =
        [
            Localize(art.Name),
            $"{Localize(category)}  ·  {Localize(target)}"
        ];

        if (meta.Length > 0) lines.Add(meta);

        lines.Add(Localize(statusText));
        lines.Add(Localize(art.Description));
        return string.Join("\n", lines);
    }
}
