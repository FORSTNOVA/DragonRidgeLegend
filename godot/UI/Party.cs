using Godot;
using System;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void Party(int selected = 0)
    {
        Refresh("Party", "Camp", .8f, .9f, .25f);

        var mates = _game.Companions;
        var mate = mates[selected];

        // 顶部标题与队伍概览
        Type("同行伙伴", 48, 24, 340, 52, 40, Cream, H.Left, true);
        Type($"{_game.Town.Name}  ·  {Localize(_game.Date)}", 50, 78, 520, 30, 18, Amber);

        int joinedCount = _game.G.Lineup.Count;

        Box(856, 30, 536, 62, .88f);
        Type($"队伍  {joinedCount + 1} 人", 880, 41, 130, 40, 19, Amber);
        Type($"生命  {Hero.Health} / {_game.MaxHealth}", 1018, 41, 184, 40, 19, Mint, H.Center);
        Type($"行动  {Hero.Actions} / {Hero.Budget}", 1210, 41, 160, 40, 19, Cream, H.Right);

        // 左侧：6 位候选队友名单与现状
        for (int i = 0; i < mates.Length; i++)
        {
            int index = i;
            var ally = mates[i];
            bool allyJoined = _game.Joined(ally.Key);
            bool allyFront = _game.InFront(ally.Key);
            bool allyCanJoin = !allyJoined && _game.JoinReason(ally.Key) == "";
            float y = 132 + i * 94;

            var card = Btn($"Mate_{ally.Key}", "", 48, y, 308, 84, () => Party(index), i == selected, 18, true);
            var inner = Surface(card, 0, 0, 308, 84);

            if (allyJoined)
                Put(inner, new ColorRect { Color = Mint }, 0, 12, 4, 60);
            else if (i == selected)
                Put(inner, new ColorRect { Color = Amber }, 0, 12, 4, 60);

            Type(ally.Name, 18, 10, 152, 32, 22, Cream, H.Left, true, false, inner);

            string status = allyJoined ? (allyFront ? "同行 · 前排" : "同行 · 后排")
                : allyCanJoin ? "可邀请" : "未同行";
            Color statusColor = allyJoined ? Mint : allyCanJoin ? Amber : Fog;
            Type(status, 174, 12, 118, 28, 16, statusColor, H.Right, false, false, inner);

            Type($"生命 {ally.Hp}  ·  防御 {ally.Defense}  ·  {(ally.Front ? "擅前排" : "擅后排")}",
                18, 46, 274, 26, 16, Fog, H.Left, false, false, inner);
        }

        // 中央留白展示营地风景与选中英雄全身立绘
        Fighter(_page, "Allies", mate.Frame, 604, 616, 420, 465);
        Box(376, 628, 456, 64, .82f);
        Type(Hero.Message, 392, 634, 424, 52, 16, Cream, H.Center, false, true);

        // 右侧：队友详情、前置条件与前后排阵型操作
        bool joined = _game.Joined(mate.Key);
        bool inFront = _game.InFront(mate.Key);
        string joinReason = _game.JoinReason(mate.Key);
        bool canJoin = !joined && joinReason == "";

        Box(856, 132, 536, 560, .91f);
        Corners(863, 139, 522, 546, 22);

        Type(mate.Name, 884, 150, 270, 42, 32, Cream, H.Left, true);
        string detailState = joined ? (inFront ? "当前：前排" : "当前：后排")
            : canJoin ? "可邀入队" : "暂未同行";
        Type(detailState, 1158, 158, 206, 30, 18, joined ? Mint : canJoin ? Amber : Fog, H.Right, true);
        Type(mate.Title, 884, 194, 480, 28, 18, Amber);

        Line(884, 228, 480);

        Type($"生命  {mate.Hp}", 884, 238, 150, 32, 19, Mint);
        Type($"防御  {mate.Defense}", 1044, 238, 150, 32, 19, Cream);
        Type($"擅长  {(mate.Front ? "前排" : "后排")}", 1204, 238, 160, 32, 19, Amber, H.Right);

        Type("被动", 884, 280, 56, 28, 17, Amber, H.Left, true);
        Type(mate.Passive, 944, 280, 420, 52, 17, Cream, H.Left, false, true);

        Type("技能", 884, 342, 56, 28, 17, Amber, H.Left, true);
        Type($"{mate.Skill}   ·   冷却 {mate.Cooldown} 回合", 944, 342, 420, 28, 18, Mint, H.Left, true);
        Type(mate.Effect, 944, 374, 420, 50, 17, Fog, H.Left, false, true);

        if (!joined)
        {
            if (canJoin)
            {
                Type("前置", 884, 434, 56, 28, 17, Mint, H.Left, true);
                Type("入队条件已满足，可立即邀请同行。", 944, 434, 420, 48, 16, Mint, H.Left, false, true);
            }
            else
            {
                Type("前置", 884, 434, 56, 28, 17, Coral, H.Left, true);
                Type(joinReason, 944, 434, 420, 52, 16, Coral, H.Left, false, true);
            }
        }
        else
        {
            string posNote = inFront == mate.Front
                ? "前排容纳 1 至 2 人，优先承受近战攻击。"
                : $"擅长{(mate.Front ? "前排" : "后排")}，可按战局调整前后排。";
            Type("站位", 884, 434, 56, 28, 17, Amber, H.Left, true);
            Type(posNote, 944, 434, 420, 48, 16, Fog, H.Left, false, true);
        }

        Line(884, 492, 480);

        Type("前排", 884, 502, 56, 28, 17, Amber, H.Left, true);
        Type(_game.Lineup(true), 944, 502, 420, 28, 17, Cream);
        Type("后排", 884, 534, 56, 28, 17, Fog, H.Left, true);
        Type(_game.Lineup(false), 944, 534, 420, 28, 17, Cream);

        Btn("Recruit", joined ? "暂离队伍" : "邀请同行", 884, 574, 234, 48,
            () => VisitTown(() => _game.ChangeParty(mate.Key), () => Party(selected)),
            !joined && canJoin, 19, joined || canJoin);

        Btn("ShiftMate", joined ? (inFront ? "调至后排" : "调至前排") : "入队后换位", 1130, 574, 234, 48,
            () => VisitTown(() => _game.Shift(mate.Key), () => Party(selected)),
            false, 19, joined && _game.CanShift(mate.Key));

        Btn("ShiftHero", _game.HeroFront ? "主角换位：前排  →  后排" : "主角换位：后排  →  前排",
            884, 632, 480, 44,
            () => VisitTown(() => _game.Shift("hero"), () => Party(selected)),
            false, 18, _game.CanShift("hero"));

        // 底部状态与导航按钮
        Line(48, 710, 1344);
        Type($"主角攻击 {_game.Attack}     防御 {_game.Defense}     前排 {_game.FrontCount} 人     金币 {Hero.Gold}",
            48, 724, 690, 56, 19, Cream);

        Btn("ToSocial", "前往交友", 764, 724, 196, 56, () => Social(), false, 20, true);
        Btn("ToAcademy", "前往学院", 976, 724, 196, 56, Academy, false, 20, true);
        Btn("Back", "返回村镇", 1188, 724, 204, 56, Village, true, 20, true, Key.Escape);
    }
}
