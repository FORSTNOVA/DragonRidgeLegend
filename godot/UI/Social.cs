using Godot;
using System;
using System.Linq;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void LocalNews(Resident npc, Conversation chat, int selected)
    {
        Modal("LocalNews", 994, 422);
        Portrait(npc,264,264,226);
        Corners(256,256,242,242);
        Play(_bank.Dialogue(npc.Name));
        Type(npc.Name,532,262,618,46,29,Amber,H.Left,true);
        Line(532,320,620);
        Type(_game.NewsFrom(chat),532,344,620,172,21,Cream,H.Left,false,true);
        Type("打听近况不消耗行动力或耐心。",264,524,620,48,17,Fog);
        Btn("Back","返回交友",928,516,220,58,() => Social(selected),true,19,true,Key.Escape,Key.Enter);
    }

    private void Social(int selected = 0)
    {
        Refresh("Social", _game.Town.Art, .8f, .95f, .4f);

        var residents = _game.Residents;
        var npc = residents[selected];
        var bond = _game.Relation(npc.Key);
        var topics = _game.Topics(npc.Key);
        var outings = _game.Outings;
        string talkReason = _game.TalkReason(npc.Key);

        // 顶部标题、资源状态与本页过周按钮
        Type($"{_game.Town.Name}  ·  城中交友", 48, 24, 560, 50, 38, Cream, H.Left, true);
        Type(_game.Date, 50, 76, 520, 28, 18, Amber);

        Box(740, 32, 498, 58, .88f);
        Type($"金币  {Hero.Gold}", 762, 41, 148, 40, 19, Amber);
        Type($"行动  {Hero.Actions} / {Hero.Budget}", 916, 41, 166, 40, 19, Cream, H.Center);
        Type($"耐心  {_game.Patience} / 3", 1086, 41, 132, 40, 19, _game.Patience > 0 ? Mint : Coral, H.Right);
        Btn("Week", "结束本周", 1252, 32, 140, 58, () => WeekFrom(() => Social(selected)), false, 18, true);

        // 左侧：本城居民列表（5~10 人，不翻页）
        int count = residents.Length;
        float gap = count > 8 ? 5f : 7f;
        float rowH = Math.Min(68f, (582f - gap * (count - 1)) / count);
        for (int i = 0; i < count; i++)
        {
            int index = i;
            var person = residents[i];
            var rel = _game.Relation(person.Key);
            float y = 118 + i * (rowH + gap);

            var item = Btn($"Npc_{person.Key}", "", 48, y, 318, rowH, () => Social(index), i == selected, 17, true);
            var inner = Surface(item, 0, 0, 318, rowH);

            if (i == selected)
                Put(inner, new ColorRect { Color = Amber }, 0, 8, 4, rowH - 16);

            float topY = rowH >= 60 ? 8 : 4;
            float botY = rowH >= 60 ? 36 : 27;

            Type(person.Name, 16, topY, 178, 24, 18, Cream, H.Left, true, false, inner);
            Type($"羁绊 {rel.Affinity:0.0}", 196, topY, 108, 24, 16, rel.Affinity > 0 ? Mint : Fog, H.Right, false, false, inner);
            Type(person.Title, 16, botY, 204, 22, 16, Fog, H.Left, false, false, inner);
            Type($"好感 {rel.Affection}", 222, botY, 82, 22, 16, Amber, H.Right, false, false, inner);
        }

        // 右上：肖像与人物信息、好感羁绊、台词
        Box(390, 118, 232, 232, .86f, true);
        Portrait(npc, 396, 124, 220);
        Corners(390, 118, 232, 232, 20);

        Box(644, 118, 748, 232, .89f);
        Type(npc.Name, 668, 128, 280, 40, 30, Cream, H.Left, true);
        Type(npc.Title, 954, 136, 228, 30, 18, Amber);
        Type(bond.Title, 1188, 136, 180, 30, 18, Mint, H.Right, true);

        Type($"好感  {bond.Affection} / 200", 668, 172, 185, 24, 16, Amber);
        Gauge(668, 198, 185, 8, bond.Affection, 200, new Color("d5a252"));

        Type($"羁绊  {bond.Affinity:0.0} / 5.0", 880, 172, 185, 24, 16, Mint);
        Gauge(880, 198, 185, 8, bond.Closeness, 50, new Color("52c4a1"));

        Type($"本周次数  {bond.Weekly} / 2", 1090, 172, 146, 34, 16, bond.Weekly >= 2 ? Coral : Cream);
        Type($"耐心  {_game.Patience} / 3", 1242, 172, 126, 34, 16, _game.Patience > 0 ? Mint : Coral, H.Right);

        Line(668, 218, 700);
        var chat = _data.Conversations.SingleOrDefault(c => c.Key == npc.Key);
        Play(_bank.Dialogue(npc.Name));
        Type(_game.Greeting(npc.Key), 668, 228, chat == null ? 700 : 532, 112, 18, Cream, H.Left, false, true);
        if (chat != null)
            Btn("News", "最近如何", 1212, 249, 156, 56, () => LocalNews(npc,chat,selected), false, 18, true, Key.N);

        // 右中：每周交谈（3 个具体谈话选项）
        bool canTalk = talkReason == "";
        Box(390, 368, 1002, 130, .89f);
        Type("每周交谈", 412, 376, 140, 30, 20, Amber, H.Left, true);
        Type(canTalk ? "每周可交谈一次，选择话题展开对话" : talkReason,
            560, 378, 810, 28, 16, canTalk ? Mint : Coral, H.Right);

        int topicCount = topics.Length;
        float topicGap = 14f;
        float topicW = (960f - topicGap * (topicCount - 1)) / topicCount;
        for (int i = 0; i < topics.Length; i++)
        {
            var topic = topics[i];
            float x = 411 + i * (topicW + topicGap);
            var btn = Btn($"Talk_{topic.Key}", "", x, 412, topicW, 74,
                () => VisitTown(() => _game.Talk(npc.Key, topic.Key), () => Social(selected)),
                false, 17, canTalk);
            var inner = Surface(btn, 0, 0, topicW, 74);
            if (!canTalk) inner.Modulate = new Color(.72f, .76f, .77f, .86f);
            Type(topic.Name, 10, 8, topicW - 20, 32, 17, Cream, H.Center, true, false, inner);
            bool freeTalk = topic.Attribute < 0;
            Type(freeTalk ? "无属性要求" : topic.Need, 10, 42, topicW - 20, 24, 16,
                freeTalk ? Fog : Amber, H.Center, false, false, inner);
        }

        // 右下：五种互动（花费、增益、锁定状态）
        Box(390, 514, 1002, 186, .91f);
        Type("城中互动", 412, 522, 140, 30, 20, Amber, H.Left, true);
        Type("消耗行动力与耐心，每周每人限两次", 560, 524, 810, 28, 16, Fog, H.Right);

        float outingGap = 12f;
        float outingW = (960f - outingGap * (outings.Length - 1)) / outings.Length;
        for (int i = 0; i < outings.Length; i++)
        {
            var outing = outings[i];
            string reason = _game.SocialReason(npc.Key, outing);
            bool enabled = reason == "";
            float x = 411 + i * (outingW + outingGap);

            var btn = Btn($"Visit_{outing.Key}", "", x, 558, outingW, 130,
                () => VisitTown(() => _game.Socialize(npc.Key, outing.Key), () => Social(selected)),
                false, 17, enabled);
            var inner = Surface(btn, 0, 0, outingW, 130);
            if (!enabled) inner.Modulate = new Color(.72f, .76f, .77f, .86f);

            Type(outing.Name, 6, 8, outingW - 12, 30, 20, Cream, H.Center, true, false, inner);

            string costText = $"行动 {outing.Cost} · 耐心 {outing.Patience}";
            Type(costText, 6, 40, outingW - 12, 24, 16, Amber, H.Center, false, false, inner);

            string gainText = outing.Affinity > 0
                ? $"好感+{outing.Affection} 羁绊+{outing.Affinity / 10d:0.0}"
                : $"好感+{outing.Affection}";
            Type(gainText, 6, 66, outingW - 12, 24, 16, Mint, H.Center, false, false, inner);

            string stateText = enabled
                ? (outing.Threshold > 0 ? $"好感 {outing.Threshold}+" : "可进行")
                : reason;
            Type(stateText, 6, 96, outingW - 12, 26, 16, enabled ? Cream : Coral, H.Center, false, false, inner);
        }

        // 底部：操作反馈与页面导航
        Box(48, 718, 906, 66, .85f);
        Type(Hero.Message, 68, 725, 866, 52, 17, Cream, H.Left, false, true);

        Btn("ToParty", "同行伙伴", 974, 722, 198, 58, () => Party(), false, 20, true);
        Btn("Back", "返回村镇", 1188, 722, 204, 58, Village, true, 20, true, Key.Escape);
    }
}
