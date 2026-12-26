using Godot;
using System;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void PartyCommands()
    {
        int count = _game.Team.Allies.Count;
        int rows = (count + 1) / 2;
        float inset = (3 - rows) * 82.5f;
        Modal("CommandPanel", 1220, 690 - 2 * inset);

        // 顶部标题与敌方目标提示
        Type("伙伴指令", 146, 80 + inset, 220, 44, 32, Cream, H.Left, true);

        string foeInfo = _game.InFormation
            ? $"{_game.PhaseName}    选定技能后可选择目标"
            : _game.Airborne
            ? $"前排   {_game.Rear.Name} ×{_game.Dragon.Guards.Count}     后排   {_game.Foe.Name}（生命 {_game.Battle.Health}）"
            : _game.HasRear
            ? $"前排：{_game.Foe.Name}     后排：{_game.Rear.Name}（生命 {_game.RearHealth}）"
            : $"当前目标：{_game.Foe.Name}";
        Type(foeInfo, 380, 78 + inset, 914, 28, 18, Amber, H.Right);
        Type($"技能占用一回合    ·    敌方目标   {_game.TargetName}", 380, 108 + inset, 914, 24, 16, Coral, H.Right);

        Line(146, 140 + inset, 1148);

        // 参战伙伴列表（最多 6 位，2×3 网格）
        int index = 0;
        foreach (var entry in _game.Team.Allies)
        {
            string key = entry.Key;
            var ally = entry.Value;
            var fellow = _game.Member(key);
            bool inFront = _game.InFront(key);
            string reason = _game.AssistReason(key);
            bool canUse = reason == "";
            bool showRear = _game.CanReachBack(key);

            int col = index % 2;
            int row = index / 2;
            float cx = col == 0 && index == count - 1 ? 438 : 146 + col * 584;
            float cy = 156 + inset + row * 165;
            index++;

            Box(cx, cy, 564, 150, .82f, canUse);
            CompanionIcon(key, cx + 14, cy + 14, 74);

            Type(fellow.Name, cx + 100, cy + 10, 152, 28, 22, Cream, H.Left, true);
            Type(inFront ? "前排" : "后排", cx + 254, cy + 12, 56, 26, 16, inFront ? Amber : Fog);

            string status = $"生命 {ally.Hp}/{fellow.Hp}";
            if (_game.Inspired(key)) status += " · 鼓舞";
            if (ally.Stun > 0) status += " · 眩晕";
            if (ally.Poison > 0) status += $" · 毒{ally.Poison}";
            if (ally.Burn > 0) status += $" · 灼烧{ally.Burn}";
            if (_game.MarksOn(key)>0) status += $" · 侵蚀{_game.MarksOn(key)}";
            bool impaired = ally.Hp <= 0 || ally.Stun > 0 || ally.Poison > 0 || ally.Burn > 0;
            Type(status, cx + 312, cy + 12, 238, 26, 16, impaired ? Coral : Mint, H.Right);

            Type(fellow.Skill, cx + 100, cy + 42, 250, 26, 17, Amber, H.Left, true);
            string cdText = ally.Cooldown > 0 ? $"冷却 {ally.Cooldown} 回合" : (canUse ? "可施放" : reason);
            Type(cdText, cx + 356, cy + 42, 194, 26, 16, canUse ? Mint : Coral, H.Right);

            Type(fellow.Effect, cx + 100, cy + 68, 450, 24, 16, Fog);

            if (showRear)
            {
                Btn($"Assist_{key}", canUse ? "施放 · 前排目标" : reason,
                    cx + 14, cy + 100, 262, 38,
                    () => AllyTurn(key, false), canUse, 16, canUse);
                Btn($"Rear_{key}", canUse ? "直击后排" : reason,
                    cx + 288, cy + 100, 262, 38,
                    () => AllyTurn(key, true), false, 16, canUse);
            }
            else
            {
                string actLabel = canUse
                    ? (key == "lina" && (_game.InFormation || _game.HasRear) ? $"施放 {fellow.Skill}（全体）" : $"施放 {fellow.Skill}")
                    : reason;
                Btn($"Assist_{key}", actLabel,
                    cx + 14, cy + 100, 536, 38,
                    () => AllyTurn(key, false), canUse, 17, canUse);
            }
        }

        // 底部主角换位与返回战斗
        Line(146, 650 - inset, 1148);

        int switchesLeft = 2 - _game.Team.Switches;
        bool canSwitch = _game.CanShift("hero");
        Type($"{_data.Hero.Name}：{(_game.HeroFront ? "前排" : "后排")}     ·     剩余换位 {switchesLeft} / 2（不耗回合）",
            146, 666 - inset, 580, 52, 18, Cream);

        Btn("SwitchRow", _game.HeroFront ? "主角换至后排" : "主角换至前排",
            746, 664 - inset, 332, 54, SwitchRow, false, 18, canSwitch);
        Btn("Back", "返回战斗",
            1100, 664 - inset, 194, 54, Combat, true, 19, true, Key.Escape);
    }
}
