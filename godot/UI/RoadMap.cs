using Godot;
using System;
using System.Linq;
using static DragonRidge.FantasySkin;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private sealed record WayTown(int Id, string Name, int MinLevel, bool Unlocked, bool ByFlag,
        string Description, string Services);
    private sealed record WayRoute(string Key, string Name, string Description, string Requirement,
        bool Unlocked, bool Cleared, bool Secret, string Risk);

    private static readonly Key[] TownHotkeys = [Key.Key1, Key.Key2, Key.Key3, Key.Key4];

    private void TownPages(int page, int pages, Action<int> flip)
    {
        Rect(36, 351, 564, 48, new Color(new Color("061419"), .54f));
        Rect(36, 351, 3, 48, new Color(GoldLeaf, .78f));
        Rect(36, 351, 564, 1, new Color(GoldLeaf, .28f));
        Rect(36, 398, 564, 1, new Color(GoldLeaf, .28f));

        Btn("PrevTowns", "上一页", 48, 357, 124, 36, () => flip(page - 1), false, 15, page > 0, Key.Pageup);
        Center($"城镇 {page + 1} / {pages}", 180, 357, 276, 36, 16, Cream, true);
        Btn("NextTowns", "下一页", 464, 357, 124, 36, () => flip(page + 1), false, 15, page + 1 < pages, Key.Pagedown);
    }

    private void RegionPages(int page, int pages, Action<int> flip)
    {
        Rect(1130, 117, 252, 36, new Color(new Color("061419"), .54f));
        Rect(1130, 117, 252, 1, new Color(GoldLeaf, .28f));
        Rect(1130, 152, 252, 1, new Color(GoldLeaf, .28f));

        Btn("PrevZones", "上页", 1134, 120, 68, 30, () => flip(page - 1), false, 14, page > 0, Key.Left);
        Center($"{page + 1} / {pages}", 1204, 120, 104, 30, 14, Cream);
        Btn("NextZones", "下页", 1310, 120, 68, 30, () => flip(page + 1), false, 14, page + 1 < pages, Key.Right);
    }

    private void World(int town) => World(town,0);

    private void World(int town, int regionPage)
    {
        var map = _game.Map;
        Refresh("Map", map.Towns[town].Art, .3f, .5f);
        var towns = _game.TownOrder.Select(index =>
        {
            var info = _game.TownInfo(index);
            var place = map.Towns[index];
            bool open = _game.CanTravel(index);
            return new WayTown(index,place.Name,place.Level,open,open && Hero.Level < place.Level,
                info.Description,string.Join("  ·  ",info.Services.Select(TownDetail.Label)));
        }).ToArray();
        var zones = map.Regions.Where(r => r.Town == town).Select(r => new WayRoute(
            r.Key, r.Name, r.Desc, _game.TravelNote(r), _game.Unlock(r), _game.Cleared(r), r.Secret, _game.Risk(r))).ToArray();
        DrawWorld(Array.FindIndex(towns,t => t.Id == town), towns, zones, regionPage, _game.Guide, World,
            id => Destination(_game.Zone(id), () => World(town,regionPage)), Village);
        if (_game.CanTravel(town) && town != Hero.Path.Town)
            Btn("Travel", "进入城镇", 618, 552, 202, 59, () => Advance(() => _game.Travel(town)), true, 21, true, Key.Enter);
    }

    private void DrawWorld(int station, WayTown[] allTowns, WayRoute[] allZones, int regionPage, string guidance,
        Action<int> selectTown, Action<string> selectZone, Action goBack)
    {
        int first = station / 4 * 4, selected = station - first;
        var towns = allTowns.Skip(first).Take(4).ToArray();
        WayTown current = allTowns[station];
        var zones = allZones.Skip(regionPage * 3).Take(3).ToArray();

        // Soft edge vignettes keep the central town illustration open and luminous.
        Fade(0, 0, 1440, 136, .80f, 0f);
        Fade(770, 0, 670, 810, 0f, .82f, true);
        Fade(0, 355, 1440, 455, 0f, .97f);
        Fade(0, 455, 660, 215, .56f, 0f, true);

        // Top header: crest, title, main-quest guidance ribbon, and Back button.
        Emblem(58, 48, 42);
        Type("远行地图", 90, 26, 160, 44, 32, Cream, H.Left, true);

        Box(264, 23, 972, 50, .86f, true);
        DrawMapTag(_page, "主线指引", 280, 35, 86, 26, GoldBright);
        Rect(378, 34, 1, 28, new Color(GoldLeaf, .42f));
        Type(guidance, 392, 26, 828, 44, 18, Cream, H.Left);

        Btn("Back", "返回", 1264, 24, 140, 48, goBack, false, 18, true, Key.Escape);
        Rect(36, 86, 1368, 1, new Color(GoldLeaf, .35f));

        // Lower-left floating chapter plate over the open town artwork.
        WayInfo(station, current, allZones.Count(z => z.Unlocked), allZones.Length);
        if (allTowns.Length > 4)
            TownPages(station/4,(allTowns.Length+3)/4,page => selectTown(allTowns[page*4].Id));

        // Right-side route atlas panel for the selected town's zones.
        const float panelX = 896f, panelY = 104f, panelW = 508f, panelH = 536f;
        Box(panelX, panelY, panelW, panelH, .84f, true);
        Corners(panelX, panelY, panelW, panelH, 20);

        if (allZones.Length > 3)
        {
            Type(current.Name,panelX+24,panelY+14,204,36,20,Cream,H.Left,true);
            RegionPages(regionPage,(allZones.Length+2)/3,page => World(current.Id,page));
        }
        else
        {
            Type($"{current.Name} · 区域名录", panelX + 24, panelY + 14, 336, 36, 22, Cream, H.Left, true);
            Type(current.Unlocked ? $"推荐 Lv.{current.MinLevel}" : $"需 Lv.{current.MinLevel}",
                panelX + 364, panelY + 18, 120, 28, 15, current.Unlocked ? Amber : Coral, H.Right);
        }
        if (allZones.Length == 0) Center("当地没有野外路线。",panelX+24,panelY+90,460,90,18,Fog);
        Divider(panelX + 24, panelY + 60, panelW - 48);

        float cardX = panelX + 20;
        float cardW = panelW - 40;
        float cardH = zones.Length <= 2 ? 156f : 138f;
        float cardGap = zones.Length <= 2 ? 18f : 10f;
        float startY = zones.Length <= 2 ? panelY + 86f : panelY + 76f;

        for (int i = 0; i < zones.Length; i++)
        {
            WayRoute zone = zones[i];
            string routeKey = zone.Key;
            float cardY = startY + i * (cardH + cardGap);

            Box(cardX, cardY, cardW, cardH, zone.Unlocked ? .78f : .56f, false);

            Color accent = zone.Secret ? Lilac
                : zone.Cleared ? Mint
                : zone.Unlocked ? GoldBright
                : GoldMuted;
            Rect(cardX + 2, cardY + 10, 3, cardH - 20, new Color(accent, zone.Unlocked ? .92f : .55f));

            string sigil = zone.Secret ? "skill"
                : zone.Cleared ? "shield"
                : zone.Unlocked ? "trees"
                : "study";
            float iconX = cardX + 26;
            float iconY = cardY + 24;
            Color iconColor = zone.Unlocked ? accent : Fog;
            ArtDraw(c => Sigils.Paint(c, sigil, new(iconX, iconY), 11, iconColor));

            Type(zone.Name, cardX + 44, cardY + 8, 180, 32, 20, zone.Unlocked ? Cream : Fog, H.Left, true);

            // Right-aligned status tags (Secret, Cleared, Locked) without overlap.
            float tagRight = cardX + cardW - 14;
            if (!zone.Unlocked)
            {
                tagRight -= 66;
                DrawMapTag(_page, "未解锁", tagRight, cardY + 12, 66, 24, Coral);
                tagRight -= 8;
            }
            else
            {
                tagRight -= 54;
                DrawMapTag(_page, zone.Risk, tagRight, cardY + 12, 54, 24, RiskColor(zone.Risk));
                tagRight -= 8;
            }
            if (zone.Cleared)
            {
                tagRight -= 66;
                DrawMapTag(_page, "已清剿", tagRight, cardY + 12, 66, 24, Mint);
                tagRight -= 8;
            }
            if (zone.Secret)
            {
                tagRight -= 54;
                DrawMapTag(_page, "秘境", tagRight, cardY + 12, 54, 24, Lilac);
            }

            float descH = cardH - 96;
            Type(zone.Description, cardX + 18, cardY + 42, cardW - 36, descH, 15,
                zone.Unlocked ? IvoryWarm : Fog, H.Left, false, true);

            Rect(cardX + 18, cardY + cardH - 56, cardW - 36, 1, new Color(GoldLeaf, .22f));

            Type(zone.Requirement, cardX + 18, cardY + cardH - 49, 286, 40, 14,
                zone.Unlocked ? Amber : Coral, H.Left, false, true);

            string enterText = zone.Unlocked ? (zone.Cleared ? "再探" : "前往") : "未解锁";
            Btn("Route_" + zone.Key, enterText, cardX + cardW - 150, cardY + cardH - 51, 136, 44,
                () => selectZone(routeKey), zone.Unlocked, 16, zone.Unlocked);
        }

        // Bottom sequential 4-town journey trail and selector buttons.
        const float trailX = 36f, trailY = 690f, townW = 309f, townH = 92f, townGap = 44f;
        const float railY = 674f;
        float townStep = townW + townGap;

        ArtDraw(c =>
        {
            for (int i = 0; i < towns.Length - 1; i++)
            {
                float x1 = trailX + i * townStep + townW * .5f + 12;
                float x2 = trailX + (i + 1) * townStep + townW * .5f - 12;
                bool open = towns[i + 1].Unlocked;

                if (open)
                {
                    c.DrawLine(new(x1, railY), new(x2, railY), new Color(GoldLeaf, .85f), 2f, true);
                    float mid = (x1 + x2) * .5f;
                    c.DrawColoredPolygon([new(mid, railY - 4), new(mid + 4, railY),
                        new(mid, railY + 4), new(mid - 4, railY)], GoldBright);
                }
                else
                {
                    for (float sx = x1; sx < x2 - 6; sx += 14)
                        c.DrawLine(new(sx, railY), new(MathF.Min(sx + 7, x2), railY),
                            new Color(GoldMuted, .55f), 1.4f, true);
                }
            }

            for (int i = 0; i < towns.Length; i++)
            {
                float cx = trailX + i * townStep + townW * .5f;
                bool isSelected = i == selected;
                bool unlocked = towns[i].Unlocked;

                if (isSelected)
                {
                    c.DrawCircle(new(cx, railY), 11, new Color(GoldBright, .22f));
                    c.DrawCircle(new(cx, railY), 7, new Color("07191e"));
                    c.DrawArc(new(cx, railY), 7, 0, Mathf.Tau, 24, GoldBright, 2f, true);
                    c.DrawColoredPolygon([new(cx, railY - 3.5f), new(cx + 3.5f, railY),
                        new(cx, railY + 3.5f), new(cx - 3.5f, railY)], Amber);
                    c.DrawColoredPolygon([new(cx - 6, railY + 10), new(cx + 6, railY + 10),
                        new(cx, railY + 16)], GoldBright);
                }
                else
                {
                    c.DrawCircle(new(cx, railY), 6, new Color("07191e"));
                    c.DrawArc(new(cx, railY), 6, 0, Mathf.Tau, 20,
                        unlocked ? GoldLeaf : new Color(GoldMuted, .65f), 1.6f, true);
                    if (unlocked) c.DrawCircle(new(cx, railY), 2.6f, Mint);
                }
            }
        });

        for (int i = 0; i < towns.Length; i++)
        {
            WayTown town = towns[i];
            int townIndex = town.Id;
            bool isSelected = i == selected;
            float tx = trailX + i * townStep;

            Button btn = Btn("Town" + townIndex, "", tx, trailY, townW, townH,
                () => selectTown(townIndex), isSelected, 18, true, TownHotkeys[i]);

            Control inner = Surface(btn, 0, 0, townW, townH);
            if (_art.TryGetValue("zones/"+_game.Map.Towns[townIndex].Key+"_card",out var card))
            {
                var backdrop=Image(inner,card,1,1,townW-2,townH-2);
                backdrop.StretchMode=TextureRect.StretchModeEnum.KeepAspectCovered;
                backdrop.Modulate=new Color(1,1,1,.32f);
            }
            if (isSelected)
            {
                inner.Draw += () =>
                {
                    inner.DrawLine(new(2, 2), new(townW - 2, 2), GoldBright, 2.2f, true);
                    inner.DrawLine(new(14, townH - 2), new(townW - 14, townH - 2),
                        new Color(GoldLeaf, .5f), 1f, true);
                };
            }

            Type($"第{first+i+1}站", 16, 11, 86, 22, 13,
                isSelected ? GoldBright : (town.Unlocked ? GoldLeaf : Fog), H.Left, false, false, inner);

            string levelLabel = town.Unlocked
                ? $"Lv.{town.MinLevel} · 已解锁"
                : $"需 Lv.{town.MinLevel} · 未解锁";
            Type(levelLabel, 108, 11, townW - 124, 22, 13,
                town.Unlocked ? Mint : Coral, H.Right, false, false, inner);

            Type(town.Name, 16, 39, isSelected ? townW - 94 : townW - 32, 38, 22,
                isSelected ? Cream : (town.Unlocked ? IvoryWarm : Fog), H.Left, true, false, inner);

            if (townIndex == Hero.Path.Town)
                DrawMapTag(inner, "所在", townW - 70, 46, 54, 24, GoldBright);
        }
    }

    private static Color RiskColor(string risk) => risk switch
    {
        "危险" => Coral, "挑战" => Amber, "轻松" => Mint,
        _ => throw new ArgumentOutOfRangeException(nameof(risk))
    };

    private void DrawMapTag(Control parent, string text, float x, float y, float w, float h, Color accent)
    {
        using var style = new StyleBoxFlat
        {
            BgColor = new Color(accent.R * .18f, accent.G * .18f, accent.B * .18f, .86f),
            BorderColor = new Color(accent, .78f),
            CornerDetail = 1,
            AntiAliasing = true
        };
        style.SetCornerRadiusAll(2);
        style.SetBorderWidthAll(1);

        var tag = Put(parent, new Panel(), x, y, w, h);
        tag.AddThemeStyleboxOverride("panel", style);
        Type(text, 0, 0, w, h, 13, accent, H.Center, false, false, tag);
    }
}
