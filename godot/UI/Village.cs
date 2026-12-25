using Godot;
using System;
using System.Linq;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void Village()
    {
        Refresh("Village", _game.Town.Art, .81f, .94f, .35f);
        Type(_game.Town.Name, 55, 32, 515, 65, 43, Cream, H.Left, true);
        string sky = (_game.Raining ? "    雨" : "") + (_game.Night ? "    夜" : "");
        Type(Localize(_game.Date) + sky, 59, 102, 682, 37, 21, Amber);
        Box(799, 41, 434, 66, .89f);
        ArtDraw(c =>
        {
            Sigils.Paint(c, "gold", new(837, 74), 16, Amber);
            Sigils.Paint(c, "potion", new(968, 74), 15, Mint);
        });
        Type($"{Hero.Gold}", 865, 54, 88, 40, 24, Amber);
        Type($"{Hero.Potions}", 995, 54, 65, 40, 24, Mint);
        Type($"行动  {Hero.Actions} / {Hero.Budget}", 1056, 54, 165, 40, 21, Cream, H.Center);
        Btn("Pause", "菜单", 1250, 41, 136, 66, () => Options(true), false, 21, true, Key.Escape);

        Box(55, 169, 349, 360, .9f);
        Corners(62, 176, 335, 346, 24);
        Type(_data.Hero.Name, 86, 192, 115, 52, 34, Cream, H.Left, true);
        Type($"{_game.Title}   Lv. {Hero.Level}", 191, 202, 182, 39, 19, Amber, H.Right);
        Line(87, 254, 286);
        Row("生命", $"{Hero.Health} / {_game.MaxHealth}", 266, Mint);
        Gauge(88, 306, 284, 10, Hero.Health, _game.MaxHealth, new Color("52c4a1"));
        Row("经验", Hero.Level == _game.LevelLimit ? "已满级" : $"{Hero.Experience} / {_game.Rank.Experience}", 325, Amber);
        Gauge(88, 365, 284, 8, Hero.Level == _game.LevelLimit ? 1 : Hero.Experience,
            Hero.Level == _game.LevelLimit ? 1 : _game.Rank.Experience, new Color("d5a252"));
        Type($"攻击   {_game.Attack}", 87, 393, 140, 42, 20, Cream);
        Type($"防御   {_game.Defense}", 233, 393, 140, 42, 20, Cream, H.Right);
        Line(87, 446, 286);
        Type($"心情   {Hero.Mood}", 87, 459, 145, 44, 19, Fog);
        Type($"疲劳   {Hero.Fatigue}", 236, 459, 137, 44, 19, Fog, H.Right);
        Type(_game.MoodTier.Label, 87, 491, 145, 24, 15, Hero.Mood < 40 ? Coral : Mint);
        Type(_game.FatigueTier.Label, 236, 491, 137, 24, 15, Hero.Fatigue >= 60 ? Coral : Mint, H.Right);
        void Row(string name, string value, float y, Color color)
        {
            Type(name, 87, y, 105, 34, 18, Fog);
            Type(value, 178, y, 195, 34, 19, color, H.Right);
        }

        Box(435, 456, 950, 73, .86f);
        Type("主线", 461, 473, 70, 38, 19, Amber, H.Left, true);
        Type(_game.Guide, 534, 473, 657, 38, 19, Cream);
        Btn("Journal", "旅途手记", 1201, 466, 165, 53, Journal, false, 19, true, Key.J);
        Btn("ShopGear", "商店装备   B", 1201, 136, 184, 48, Armory, false, 19, true, Key.B);
        Btn("Notes", "城镇见闻", 1201, 194, 184, 48, Rumors, false, 19, true, Key.T);
        Btn("Chapel", "女神殿   G", 1201, 252, 184, 48, Chapel, false, 19, true, Key.G);
        if (_game.G.Weekly != null)
            Btn("Bulletin", "本周周报   Y", 1201, 310, 184, 48, () => Weekly(Village), false, 19, true, Key.Y);
        int ready = _game.Companions.Count(m => _game.JoinReason(m.Key) == "");
        string state = ready > 0 ? $"可邀请 {ready}" : $"同行 {_game.G.Lineup.Count}";
        Btn("Party", $"同伴营地  ·  {state}", 435, 375, 269, 57, () => Party(), ready > 0, 19, true, Key.P);
        Btn("Social", "城中交友", 720, 375, 209, 57, () => Social(), false, 19, true, Key.F);
        Btn("Academy", "学院与天赋", 945, 375, 214, 57, Academy, false, 19, true, Key.A);
        if (_game.HasTraveled)
            Btn("Again", $"再探{_game.Area.Name}", 1175, 375, 210, 57,
                () => Destination(_game.Area, Village), false, 18, true, Key.R);
        else Btn("World", "远行地图", 1175, 375, 210, 57, () => World(Hero.Path.Town), false, 19, true, Key.M);
        Box(55, 568, 1330, 198, .92f);
        Btn("Agenda", "日程表   D", 84, 583, 143, 46, () => AgendaView(), false, 18, true, Key.D);
        Type(Hero.Message, 249, 589, 893, 37, Hero.Message.Length > 44 ? 16 : 19, Cream);
        Btn("Week", "结束本周", 1184, 583, 169, 46,
            () => WeekFrom(Village), false, 17, true, Key.W);
        Line(84, 643, 1269);
        void Job(Errand id, string name, string icon, string help, float x, Key key) =>
            Inlay(id.ToString(), name, x, 661, 219, 82, icon, help, () => Advance(() => _game.Do(id)), false, _game.Can(id), key);
        Job(Errand.Smith, _game.SmithJob.Name, "smith", $"行动 {_game.SmithJob.Cost}  ·  赚 {_game.SmithJob.Income} 金", 84, Key.Key1);
        var combat = _data.Schedule.Jobs["combat"];
        Job(Errand.Study, combat.Name, "study", $"行动 {combat.Cost}  ·  练体魄", 317, Key.Key2);
        Inlay("Inn", "前往旅店", 550, 661, 219, 82, "inn", "休息  ·  疗伤", Lodge, false, true, Key.Key3);
        Job(Errand.Shop, "购买药水", "potion", $"每瓶 {_game.PotionPrice} 金", 783, Key.Key4);
        if (!_game.HasTraveled)
            Inlay("Explore", "前往" + _game.Area.Name, 1016, 661, 337, 82, "trees", _game.TravelNote(_game.Area),
                () => Destination(_game.Area, Village), true, true, Key.Enter);
        else
            Inlay("Explore", "远行地图", 1016, 661, 337, 82, "trees", "探索区域  ·  前往城镇",
                () => World(Hero.Path.Town), true, true, Key.Enter);
    }

    private void Destination(Region region, Action back, bool patrol = false, int page = 0)
    {
        Refresh("Destination", region.Art, .85f, .91f, .5f);
        var mode = _game.L.Classic ? $"险境   × {region.Scale:0.##}" : "旅途";
        Type($"{_game.Map.Towns[region.Town].Name}     /     {(region.Secret ? "秘境" : "野外探索")}     /     Lv. {region.Level}    /    {mode}",
            70, 50, 785, 36, 18, Amber);
        Type(patrol ? "深林巡猎" : region.Name, 67, 95, 640, 78, 52, Cream, H.Left, true);
        if (region.Key == "woods" && Hero.Path.Entered.Contains("woods"))
            Btn("Patrol", patrol ? "返回林缘" : Hero.Level < 3 ? "3 级开放深林巡猎" : "深林巡猎   ·   X", 1060, 77, 300, 59,
                () => Destination(region, back, !patrol), patrol, 19, Hero.Level >= 3, Key.X);
        Type(patrol ? "3 级可追踪暗影游侠，4 级起可能遭遇暗影狼崽。" : region.Desc, 71, 187, 675, 96, 22, Cream, H.Left, false, true);
        string target = _game.Hunt(region);
        if (target != "")
        {
            var foe = _data.Foes.Single(m => m.Key == target);
            Type($"追踪目标    {foe.Name}    ·    最多再探 {_game.HuntsLeft(region)} 次必定遇到", 71, 251, 837, 48, 19, Amber);
        }
        Box(70, 314, 1300, 355, .91f);
        var pool=Type("可能遭遇", 107, 328, 130, 50, 27, Amber, H.Left, true);
        pool.MouseFilter=Control.MouseFilterEnum.Stop;
        pool.TooltipText = Localize(_data.Extra.Terms["pool_name_" + region.Key]);
        string risk = _game.Risk(region);
        DrawMapTag(_page,risk,242,339,68,30,RiskColor(risk));
        Type($"你 Lv. {Hero.Level}    /    推荐 Lv. {region.Level}", 334, 334, 278, 41, 17, FantasySkin.IvoryWarm);
        string tip = region.Key == "dream_realm" ? "点击敌人查看情报" : _data.Extra.Terms["zone_tip_" + region.Key];
        Type(tip, 616, 334, 709, 41, 18, Fog, H.Right);
        Line(107, 389, 1218);
        var all = patrol ? _game.PatrolRoster : region.Roster();
        const int perPage = 5;
        int pages = (all.Length + perPage - 1) / perPage;
        var roster = all.Skip(page * perPage).Take(perPage).ToArray();
        if (pages > 1)
        {
            Btn("PrevRoster", "上页", 870, 224, 140, 54, () => Destination(region, back, patrol, page - 1),
                false, 18, page > 0, Key.Left);
            Center($"{page + 1} / {pages}", 1016, 224, 188, 54, 20, Amber);
            Btn("NextRoster", "下页", 1210, 224, 140, 54, () => Destination(region, back, patrol, page + 1),
                false, 18, page + 1 < pages, Key.Right);
        }
        float w = 1240f / roster.Length;
        for (int i = 0; i < roster.Length; i++)
        {
            int index = roster[i];
            var monster = _game.EnemyAt(index, region);
            float x = 100 + w * i;
            var card = Btn("File" + index, "", x + 6, 403, w - 12, 239,
                () => Dossier(monster, () => Destination(region, back, patrol, page)));
            var inner = Surface(card, 0, 0, w - 12, 239);
            float center = (w - 12) / 2;
            Enemy(inner, monster, center, 150, 188, 139);
            Type(monster.Name, 0, 152, w - 12, 39, 21, Cream, H.Center, true, false, inner);
            bool beaten = patrol ? Hero.Path.Defeated.Contains(index) : _game.DefeatedHere(region,index);
            string description = beaten ? "已击败" : monster.Boss ? "首领" : "未击败";
            Type($"{description}  ·  生命 {monster.Hp}  攻击 {monster.Attack}", 0, 196, w - 12, 30,
                15, beaten ? Mint : Amber, H.Center, false, false, inner);
        }
        Type($"行动  {Hero.Actions} / {Hero.Budget}      生命  {Hero.Health} / {_game.MaxHealth}      药水  {Hero.Potions}", 74, 702, 780, 64, 22, Cream);
        Btn("Cancel", "返 回", 861, 705, 187, 62, back, false, 21, true, Key.Escape);
        bool can = _game.CanGo(region);
        string charge = $"出发  ·  {_game.JourneyCost(region)}";
        Btn("Depart", can ? charge : _game.TravelNote(region),
            1066, 705, 304, 62, () => Advance(() => _game.Depart(region.Key, patrol)), true, charge.Length > 16 ? 16 : 21, can, Key.Enter);
    }

    private void Dossier(Monster monster, Action back)
    {
        Modal("Dossier", 990, 524);
        Enemy(_page, monster, 451, 564, 340, 328);
        string headline = monster.Key switch
        {
            "dark_mage" => _data.Extra.Terms["npc_name_zeras"] + "  ·  " + _data.Extra.Terms["npc_title_zeras"],
            "netharion" => _data.Extra.Terms["npc_name_netharion"] + "  ·  " + _data.Extra.Terms["npc_title_netharion"],
            _ => monster.Boss ? "首 领" : "敌 情"
        };
        Type(headline, 665, 188, 463, 40, headline.Length > 24 ? 14 : 18, Amber);
        Type(monster.Name, 663, 228, 473, 60, 34, Cream, H.Left, true);
        Type($"生命 {monster.Hp}     攻击 {monster.Attack}     防御 {monster.Defense}     经验 {monster.Experience}",
            665, 300, 478, 38, 18, Mint);
        Type($"招式   {_game.AbilityName(monster)}", 665, 340, 463, 36, 18, Amber);
        string story = Localize(monster.Story).Replace("\n\n", "\n");
        Type(story, 665, 390, 499, 170, story.Length > 102 ? 17 : 18, Cream, H.Left, false, true);
        Btn("Back", "返 回", 907, 579, 228, 56, back, true, 20, true, Key.Escape, Key.Enter);
    }
}
