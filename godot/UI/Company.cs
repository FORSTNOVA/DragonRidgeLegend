using Godot;
using System;
using System.Linq;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private void VisitTown(Action command, Action reopen)
    {
        var before = Progress();
        command();
        if (Commit())
        {
            ProgressSounds(before);
            if (Hero.Stage == Stage.Village) reopen();
            else ShowStage();
        }
    }

    private void WeekFrom(Action reopen)
    {
        var exam = _game.Exams.SingleOrDefault(e => e.Week == _game.WeekNumber + 1);
        string next = exam == null ? "下周恢复行动力、耐心和交谈次数。" :
            $"下周有 {exam.Grade} 级考核，需 {exam.Count} 项基础属性达到 {exam.Threshold}。";
        Confirm("结束本周", $"剩余 {Hero.Actions} 点行动力不会保留。\n{next}", "进入下周",
            () =>
            {
                _game.Do(Errand.NextWeek);
                if (Commit()) Weekly(reopen);
            }, reopen);
    }

    private void Portrait(Resident npc, float x, float y, float size)
    {
        if (ModIcon("npc/npc_"+npc.Key,x,y,size)) return;
        Face(npc.Frame,x,y,size);
    }

    private void Face(int frame, float x, float y, float size)
    {
        var sheet = ReadAsset<Texture2D>($"res://Art/Faces{frame / 12 + 1}.png");
        float w = sheet.GetWidth() / 4f, h = sheet.GetHeight() / 3f;
        var area = new Rect2(frame % 4 * w, frame % 12 / 4 * h, w, h).Grow(-7);
        var image = Image(_page, new AtlasTexture { Atlas = sheet, Region = area, FilterClip = true }, x,y,size,size);
        image.TextureFilter = TextureFilterEnum.LinearWithMipmaps;
    }

    private void CompanionIcon(string key, float x, float y, float size)
    {
        if (ModIcon("npc/npc_"+key,x,y,size)) return;
        if (key == "silverwing")
        {
            Rect(x,y,size,size,new Color("1e434f"));
            var sheet = ReadAsset<Texture2D>("res://Art/Allies.png");
            var area = new AtlasTexture { Atlas = sheet, Region = new Rect2(265,510,218,218), FilterClip = true };
            Image(_page,area,x,y,size,size).TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        }
        else Face(key switch
        {
            "alwyn" => 34, "lina" => 35,
            _ => _data.Guild.Residents.Single(n => n.Key == key).Frame
        },x,y,size);
    }

    private void StoryPortrait(Episode scene)
    {
        var scenes = _data.Guild.Scenes;
        if (scene.Art == "Camp")
        {
            var ally = _game.Companions.Single(m => scenes["invite_"+m.Key] == scene);
            Fighter(_page,"Allies",ally.Frame,700,585,505,483);
        }
        else if (scenes.Any(s => s.Value == scene && (s.Key.StartsWith("first_", StringComparison.Ordinal) ||
            s.Key.StartsWith("trust_", StringComparison.Ordinal))))
        {
            var who = _data.Guild.Residents.Single(n => scenes["first_"+n.Key] == scene || scenes["trust_"+n.Key] == scene);
            Box(565,127,310,310,.92f,true);
            Portrait(who,574,136,292);
            Corners(565,127,310,310);
        }
    }

    private void SwitchRow()
    {
        _game.Shift("hero");
        if (Commit()) Combat();
    }

    private void AllyTurn(string key, bool rear)
    {
        CombatView(key);
        TakeTurn(Move.Assist, key, rear);
    }

    private void TeamBar(int offset)
    {
        int count = _game.Team.Allies.Count;
        float y = 579 - count * 52;
        Box(40, y-9, 193, 52*count+14, .91f);
        foreach (var (id, ally) in _game.Team.Allies)
        {
            var who = _game.Member(id);
            Color color = ally.Hp == 0 ? Fog : _game.TargetKey == id ? Coral : Cream;
            CompanionIcon(id,50,y+3,40);
            Type(who.Name,99,y,95,23,16,color);
            Type(_game.InFront(id) ? "前" : "后",195,y,24,23,15,Amber,H.Right);
            string turns = ally.Hp == 0 ? "倒下" : ally.Stun > 0 ? "眩晕" : ally.Cooldown > 0 ? $"{ally.Cooldown} 回合" : "就绪";
            Type($"{ally.Hp}",99,y+20,53,22,14,Mint);
            Type(turns,150,y+20,69,22,14,ally.Hp > 0 && ally.Cooldown == 0 ? Mint : Fog,H.Right);
            Gauge(100,y+43,118,3,ally.Hp,who.Hp, Mint);
            y += 52;
        }
        Btn("Allies","伙伴指令   Q",615,170+offset,210,50,PartyCommands,true,18,true,Key.Q);
        Box(604,230+offset,232,38,.84f);
        Center($"敌方目标   {_game.TargetName}",604,230+offset,232,38,17,Coral);
    }
}
