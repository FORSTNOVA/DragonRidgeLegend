using Godot;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void Facility(bool palace)
    {
        Refresh("Facility", _game.Town.Art, .62f, .86f, .55f);

        var host = _game.Host(palace);
        var place = _game.Place(palace);

        // 顶部地名、地点标题与公会等阶
        Type($"{_game.Town.Name}   ·   {(palace ? "白垩王庭" : "公会分部")}",
            84, 46, 620, 30, 18, Amber, H.Left, true);
        Type(place.Title, 84, 78, 860, 48, 36, Cream, H.Left, true);

        if (!palace)
        {
            Box(980, 56, 376, 62, .88f);
            Type("公会等阶", 1004, 68, 120, 38, 18, Fog, H.Left, true);
            Type(_game.GuildRank, 1128, 66, 204, 40, 22, Amber, H.Right, true);
        }

        Line(84, 138, 1272);

        // 左侧人物半身像卡片（270×270 居中展示）
        Box(84, 164, 334, 472, .91f, true);
        Corners(92, 172, 318, 456, 22);
        Portrait(host, 116, 196, 270);
        Line(116, 488, 270);
        Type(host.Title, 108, 504, 286, 28, 17, Amber, H.Center);
        Type(host.Name, 108, 536, 286, 44, 28, Cream, H.Center, true);
        Type(_game.Town.Name, 108, 586, 286, 28, 17, Fog, H.Center);

        // 右侧地点简介与专属区域
        Box(448, 164, 908, 472, .92f, true);
        Corners(456, 172, 892, 456, 22);

        Type("地标见闻", 486, 192, 180, 30, 19, Amber, H.Left, true);
        Line(486, 230, 832);
        Type(place.Lines[0].Body, 486, 246, 832, 140, 20, Cream, H.Left, false, true);

        if (palace)
        {
            // 王宫页：突出王子原话
            Rect(486, 408, 832, 196, new Color(Ink, .56f));
            Rect(486, 408, 5, 196, Amber);
            Type("王子的低语", 514, 422, 360, 30, 19, Amber, H.Left, true);
            Type(place.Lines[1].Body, 514, 462, 780, 128, 20, Cream, H.Left, false, true);
        }
        else
        {
            // 公会页：显示等阶与艾琳娜邀请 / 同伴营地入口
            Rect(486, 412, 832, 192, new Color(Ink, .52f));
            Rect(486, 412, 5, 192, Mint);
            Type("公会手记", 514, 428, 220, 30, 19, Mint, H.Left, true);
            Type($"同行伙伴   {_game.G.Lineup.Count} 人", 960, 428, 334, 30, 19, Amber, H.Right, true);
            Rect(514, 468, 780, 1, new Color(Amber, .22f));

            if (_game.Town.Key == "boulder" && !_game.Joined("elena"))
            {
                string reason = _game.JoinReason("elena");
                bool canInvite = reason == "";
                Type("艾琳娜同行邀约", 514, 486, 360, 30, 19, Cream, H.Left, true);
                Type(canInvite ? "同行条件已达成，可邀艾琳娜加入队伍。" : reason,
                    514, 524, 520, 62, 18, canInvite ? Mint : Coral, H.Left, false, true);
                Btn("InviteElena", "邀请艾琳娜", 1062, 516, 232, 56,
                    InviteElena, true, 19, canInvite, Key.Enter);
            }
            else
            {
                Type("冒险者公会整备", 514, 486, 360, 30, 19, Cream, H.Left, true);
                Type("前往同伴营地查看同行伙伴状态、技能与前后排阵型。",
                    514, 524, 520, 62, 18, Fog, H.Left, false, true);
                Btn("Camp", "同伴营地", 1062, 516, 232, 56,
                    () => Party(), true, 19, true, Key.Enter);
            }
        }

        // 底部返回城镇见闻
        Line(84, 672, 1272);
        Type("Esc    返回城镇见闻",
            84, 700, 960, 36, 18, Fog);
        Btn("Back", "城镇见闻", 1152, 692, 204, 54, Rumors, false, 19, true, Key.Escape);
    }

    private void Dispatches(int page = 0)
    {
        Modal("Dispatches", 1250, 700);

        var events = _game.L.Events;
        int count = events.Count;
        const int perPage = 6;
        int pages = count == 0 ? 1 : (count + perPage - 1) / perPage;
        int start = page * perPage;

        // 顶部标题、条数与页码
        Type("行旅日志", 138, 80, 260, 44, 34, Amber, H.Left, true);
        Type($"最近 {count} 条记录   ·   最多保留 60 条",
            640, 88, 662, 32, 18, Cream, H.Right);
        Line(138, 138, 1164);

        // 日志条目列表（每页 6 条，最新在最前）
        if (count == 0)
        {
            Rect(138, 154, 1164, 486, new Color(Ink, .5f));
            Type("抵达城镇或完成活动后，记录会出现在这里。", 178, 376, 1084, 40, 20, Fog, H.Center);
        }
        else
        {
            const float rowH = 70, stepY = 82;
            for (int i = 0; i < perPage && start + i < count; i++)
            {
                int index = start + i;
                float ry = 154 + i * stepY;
                string flat = Localize(events[index]).Replace("\r", "").Replace("\n", " ");
                int limit=English ? 88 : 44;
                string preview = flat.Length > limit ? flat[..limit] + "…" : flat;

                var row = Btn("Event" + i, "", 138, ry, 1164, rowH,
                    () => ReadDispatch(index, page), false, 18, true);
                var inner = Surface(row, 0, 0, 1164, rowH);

                Put(inner, new ColorRect { Color = index == 0 ? Amber : Mint }, 2, 12, 4, 46);
                Type($"{index + 1:00}", 24, 18, 48, 34, 18, Amber, H.Left, true, false, inner);
                Type(preview, 84, 18, 944, 34, 18, index == 0 ? Cream : new Color(Cream, .9f),
                    H.Left, false, false, inner);
                Type("查看全文  ›", 1036, 18, 108, 34, 17, Fog, H.Right, false, false, inner);
            }
        }

        // 底部翻页与返回旅途手记
        Line(138, 654, 1164);
        Btn("Prev", "上一页", 138, 672, 168, 52, () => Dispatches(page - 1), false, 18, page > 0, Key.Left);
        Type($"第 {page + 1} / {pages} 页", 322, 680, 168, 36, 18, Amber, H.Center);
        Btn("Next", "下一页", 506, 672, 168, 52, () => Dispatches(page + 1), false, 18, page + 1 < pages, Key.Right);
        Btn("Back", "旅途手记", 1094, 672, 208, 52, Journal, true, 19, true, Key.Escape);
    }
}
