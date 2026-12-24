using System.IO;
using System.Linq;
using Godot;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void Chapters()
    {
        Modal("Chapters", 1168, 710);
        Center("章 节 试 玩", 328, 85, 784, 57, 36, Amber, true);
        Center("1 至 6 和险境决战共用章节试玩档。正常旅程、同伴试玩各自独立。", 209, 146, 1022, 37, 19, Cream);
        bool previous = File.Exists(_trialSave);

        void Start(System.Func<Chapter,Adventure> route, string file)
        {
            Adventure game;
            try { game = route(_data); }
            catch (System.InvalidOperationException error) when (_variant.Length > 0)
            {
                GD.PushError($"DRL_ROUTE_FAIL {_variant}: {error}");
                Confirm("无法抵达试玩地点", "当前模组下的固定路线未能走通。存档未改动。\n请检查模组设置或自行开始旅程。",
                    "查看模组", () => Addons(false,0), Chapters);
                return;
            }
            StartJourney(game,file);
        }
        void SelectChapter(string name, System.Func<Chapter,Adventure> route)
        {
            if (previous)
                Confirm("前往" + name, "上一次的章节试玩自动档将移至备份。\n正常旅程和同伴试玩都会保留。",
                    "确认出发", () => Start(route, _trialSave), Chapters);
            else Start(route, _trialSave);
        }
        Btn("Showdown", "险境决战   ·   8", 1016, 88, 230, 54,
            () => SelectChapter("险境决战", ChapterRoute.Showdown), false, 20, true, Key.Key8);
        Key[] shortcuts = [Key.Key1, Key.Key2, Key.Key3, Key.Key4, Key.Key5, Key.Key6];
        for (int i = 0; i < ChapterRoute.Stops.Length; i++)
        {
            var zone = _data.World.Regions.Single(r => r.Key == ChapterRoute.Stops[i]);
            var town = _data.World.Towns[zone.Town];
            void Select() => SelectChapter(zone.Name, data => ChapterRoute.Start(data, zone.Key));
            var card = Btn("Chapter_" + zone.Key, "", 189 + 360 * (i % 3), 204 + 217 * (i / 3),
                342, 201, Select, false, 20, true, shortcuts[i]);
            var painting = Image(card, ReadAsset<Texture2D>($"res://Art/{zone.Art}.png"), 7, 7, 328, 131);
            painting.StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered;
            painting.TextureFilter = TextureFilterEnum.LinearWithMipmaps;
            Put(card, new ColorRect { Color = new Color(Ink, .85f) }, 7, 7, 105, 34);
            Type($"{i + 1:00}   /   Lv.{zone.Level}", 7, 7, 105, 34, 16, Amber, H.Center, false, false, card);
            Type(zone.Name, 19, 140, 173, 56, 24, Cream, H.Left, true, false, card);
            Type(town.Name, 179, 142, 143, 53, 17, Fog, H.Right, false, false, card);
        }
        Line(194, 640, 1052);
        Btn("Back", "返回标题", 194, 663, 188, 56, TitleScreen, false, 20, true, Key.Escape);
        bool squad = File.Exists(_partySave);
        void Patrol() => Start(CompanionRoute.Start, _partySave);
        Btn("TrialParty", squad ? "重玩同伴篇" : "同伴试玩   ·   山道伏击", 407, 663, squad ? 242 : 518, 56, () =>
        {
            if (squad) Confirm("同伴试玩", "重新开始会备份上次的同伴试玩进度。\n正常旅程和章节档都会保留。", "重新开始", Patrol, Chapters);
            else Patrol();
        }, !squad, 20, true, Key.Key7);
        if (squad)
            Btn("PartyResume", "继续同伴篇", 664, 663, 261, 56, () =>
            {
                _save = _partySave;
                Resume();
            }, true, 20, true, Key.P);
        if (previous)
        {
            Btn("ContinueTrial", "继续章节试玩   ›", 957, 663, 289, 56, () =>
            {
                _save = _trialSave;
                Resume();
            }, true, 21, true, Key.Enter);
        }
        else Type("快捷键   1 至 6 章节   /   7 同伴", 929, 663, 317, 56, 17, Fog, H.Right);
    }
}
