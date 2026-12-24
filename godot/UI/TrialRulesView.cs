using Godot;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void TrialRules()
    {
        Refresh("TrialRules", "Whisper", .69f, .91f, .2f);

        // 顶部标题
        Center("启 程 难 度", 320, 26, 800, 52, 40, Cream, true);
        Divider(520, 86, 400);
        Center("在踏上新旅程前，选择适合你的冒险节奏", 320, 96, 800, 32, 18, Amber);

        // 左卡：旅途（标准难度）
        Box(104, 140, 596, 528, .93f, true);
        Corners(112, 148, 580, 512, 22);
        Image(_page, ReadAsset<Texture2D>("res://Art/Ashford.png"), 122, 158, 560, 214).StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered;
        Rect(122, 336, 560, 36, new Color(Ink, .74f));
        Type("01  ·  标准难度", 136, 340, 240, 28, 17, Mint, H.Left, true);
        Type("重剧情  ·  轻养成", 414, 340, 254, 28, 17, Cream, H.Right);

        Type("旅 途", 134, 386, 220, 42, 32, Cream, H.Left, true);
        Type("图鉴基础数值", 364, 396, 306, 28, 18, Mint, H.Right, true);
        Line(134, 436, 536);
        Type("· 敌人采用图鉴基础数值，战斗节奏明快平稳。", 134, 448, 536, 40, 18, Cream, H.Left, false, true);
        Type("· 适合偏重剧情体验、同伴同行与轻松探索的玩家。", 134, 496, 536, 62, 18, Fog, H.Left, false, true);
        Btn("Standard", "选择「旅途」出发   [1 / Enter]", 134, 588, 536, 56,
            () => LaunchNew(false), true, 20, true, Key.Enter, Key.Key1);

        // 右卡：险境（原版分区倍率）
        Box(740, 140, 596, 528, .93f, true);
        Corners(748, 148, 580, 512, 22);
        Image(_page, ReadAsset<Texture2D>("res://Art/Peak.png"), 758, 158, 560, 214).StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered;
        Rect(758, 336, 560, 36, new Color(Ink, .74f));
        Type("02  ·  原版倍率", 772, 340, 240, 28, 17, Coral, H.Left, true);
        Type("重规划  ·  强养成", 1050, 340, 254, 28, 17, Amber, H.Right);

        Type("险 境", 770, 386, 220, 42, 32, Cream, H.Left, true);
        Type("分区倍率强化", 1000, 396, 306, 28, 18, Coral, H.Right, true);
        Line(770, 436, 536);
        Type("· 敌人属性和经验随区域提升，最高为 1.8 倍。",
            770, 448, 536, 60, 18, Cream, H.Left, false, true);
        Type("· 金币奖励不变，适合喜欢养成和战术挑战的玩家。",
            770, 496, 536, 60, 18, Fog, H.Left, false, true);
        Btn("Classic", "选择「险境」出发   [2]", 770, 588, 536, 56,
            () => LaunchNew(true), false, 20, true, Key.Key2);

        // 底部共通规则与返回
        Box(104, 684, 1004, 72, .86f);
        Rect(106, 692, 4, 56, Amber);
        Type("两种难度均保留完整剧情、成就与周目。战败会失去装备、金币和祝福。",
            128, 704, 960, 34, 18, Cream);
        Btn("Back", "返回标题", 1132, 692, 204, 56, TitleScreen, false, 20, true, Key.Escape);
    }
}
