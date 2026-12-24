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
        Center("从选定地点的首次出发开始，沿用前面章节获得的装备和历练。", 230, 146, 980, 37, 19, Cream);
        bool previous = File.Exists(_trialSave);
        Key[] shortcuts = [Key.Key1, Key.Key2, Key.Key3, Key.Key4, Key.Key5, Key.Key6];
        for (int i = 0; i < ChapterRoute.Stops.Length; i++)
        {
            var zone = _data.World.Regions.Single(r => r.Key == ChapterRoute.Stops[i]);
            var town = _data.World.Towns[zone.Town];
            void Start()
            {
                _game = ChapterRoute.Start(_data, zone.Key);
                _save = _trialSave;
                SaveAndShow();
            }
            void Select()
            {
                if (previous)
                    Confirm("前往" + zone.Name, "将覆盖上一次的章节试玩进度。\n你的正常旅程会完整保留。", "确认出发", Start, Chapters);
                else Start();
            }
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
        Type("章节试玩独立存档，不会改动正常旅程。", 413, 663, 498, 56, 19, Mint);
        if (previous)
        {
            Btn("ContinueTrial", "继续上次试玩   ›", 957, 663, 289, 56, () =>
            {
                _save = _trialSave;
                Resume();
            }, true, 21, true, Key.Enter);
        }
        else Type("按 1 至 6 或点击章节出发", 917, 663, 329, 56, 18, Fog, H.Right);
    }
}
