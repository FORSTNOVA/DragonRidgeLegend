using System;
using System.Globalization;
using System.Linq;

namespace DragonRidge;

public enum DebugAction { Message, Save, Scene, Showdown }
public record DebugResult(string Text, DebugAction Action = DebugAction.Message);

public sealed partial class Adventure
{
    internal const string CommandHelp =
        "stats / flags / events  查看状态、标记或最近的行动记录\n" +
        "gold ±N / level N / heal / fatigue N / mood N  调试角色，省略数字可查询\n" +
        "battle 区域ID  按正常条件出发    event 剧情ID  预览台词    endgame  终局试玩";

    // Only the explicitly enabled developer session calls this parser. Commands
    // name game operations. Console text is never passed to a script engine.
    internal DebugResult DeveloperCommand(string text)
    {
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (words.Length is < 1 or > 2) return new(CommandHelp);
        string name = words[0];
        if (words.Length == 1)
        {
            switch (name)
            {
                case "help": return new(CommandHelp);
                case "stats":
                    return new($"Lv. {S.Level}   生命 {S.Health}/{MaxHealth}   攻击 {Attack}   防御 {Defense}   金币 {S.Gold}\n" +
                        string.Join("   ", StatNames.Select((s, i) => $"{s} {Stat(i):0.##}")) +
                        $"\n第 {WeekNumber} 周   行动 {S.Actions}   疲劳 {S.Fatigue}   心情 {S.Mood}");
                case "flags":
                    return new($"已进入  {string.Join(", ", P.Entered)}\n已读  {string.Join(", ", P.Read)}\n" +
                        $"结局  {string.Join(", ", P.Endings)}\n英雄之刃 {P.HasBlade}   龙契 {Contact}   暗蚀 {G.Darkness}");
                case "events": return new($"最近 {L.Events.Count} 条记录\n" + string.Join("\n", L.Events));
                case "level": return new($"等级 {S.Level}");
                case "gold": return new($"金币 {S.Gold}");
                case "fatigue": return new($"疲劳 {S.Fatigue}");
                case "mood": return new($"心情 {S.Mood}");
                case "heal":
                    S.Health = MaxHealth;
                    return new($"生命恢复至 {MaxHealth}", DebugAction.Save);
                case "endgame": return new("进入险境决战", DebugAction.Showdown);
                default: return new("指令或参数有误，请输入 help。");
            }
        }
        string arg = words[1];
        if (name == "event")
            return Map.Scenes.ContainsKey(arg) || Data.Guild.Scenes.ContainsKey(arg)
                ? new(arg, DebugAction.Scene) : new($"没有这段剧情  {arg}");
        if (name == "battle")
        {
            if (S.Stage != Stage.Village) return new("只能从城镇出发。");
            if (!Map.Regions.Any(z => z.Key == arg)) return new("可选区域  " + string.Join(", ", Map.Regions.Select(z => z.Key)));
            var zone = Zone(arg);
            if (!CanGo(zone)) return new(TravelNote(zone));
            Depart(arg);
            return new("前往" + zone.Name, DebugAction.Save);
        }
        if (name is not ("gold" or "level" or "mood" or "fatigue")) return new("未知指令，请输入 help。");
        if (!int.TryParse(arg, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int value))
            return new("参数必须是整数。");
        if (name == "gold")
        {
            long balance = (long)S.Gold + value;
            if (balance is < 0 or > 99999999) return new("调整后金币必须在 0 到 99999999 之间。");
            S.Gold = (int)balance;
            return new($"金币 {S.Gold}", DebugAction.Save);
        }
        if (name == "level")
        {
            if (S.Stage != Stage.Village) return new("只能在城镇提升等级。");
            if (value <= S.Level || value > Data.Levels.Length)
                return new($"目标等级必须高于当前等级，最高 {Data.Levels.Length} 级。");
            int required = Data.Levels.Skip(S.Level - 1).Take(value - S.Level).Sum(r => r.Experience);
            int promoted = GainExperience(required - S.Experience);
            ScheduleGrowth(promoted);
            if (promoted == 2) S.Stage = Stage.Growth;
            else PlayQueue(Stage.Village);
            return new($"等级 {S.Level}", DebugAction.Save);
        }
        if (value is < 0 or > 100) return new("心情和疲劳必须在 0 到 100 之间。");
        if (name == "mood") S.Mood = value;
        else S.Fatigue = value;
        return new($"心情 {S.Mood}   疲劳 {S.Fatigue}", DebugAction.Save);
    }
}
