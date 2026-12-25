using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace DragonRidge;

public sealed class StoryProgress
{
    public HashSet<string> Flags { get; set; } = [];
    public HashSet<string> Awards { get; set; } = [];
    public string Quest { get; set; } = "";
    public int AssignedAt { get; set; }
    internal bool Used => Flags.Count!=0 || Awards.Count!=0 || Quest.Length!=0;
}

public sealed partial record Chapter
{
    internal Dictionary<string,List<Action<Adventure>>> Commands { get; } = [];
    internal Dictionary<string,Func<Adventure,bool>> Conditions { get; } = [];
    internal HashSet<string> ScriptFlags { get; } = [];
    internal HashSet<string> ScriptAwards { get; } = [];
    internal HashSet<string> ScriptQuests { get; } = [];
    internal HashSet<string> Meetings { get; } = [];

    // Resolve references only once, after the complete set of winning mod rows
    // and graph edits is known. Each running game owns its own progress.
    private void BindStory()
    {
        Adventure.BindConditions(this);
        foreach (var (key,scene) in World.Scenes) BindPages(key,scene.Lines);
        BindPages("Opening",Opening);
        BindPages("Forest",Forest);
        BindPages("Growth",Growth);
        foreach (var (trigger,part) in Extra.Interludes) part.Bind(trigger,this);
        var assigned=Extra.Leads.Values.Concat(Extra.Links.Values).Concat(ScriptQuests).ToHashSet();
        foreach (var quest in Extra.Requests)
            if (!assigned.Contains(quest.Key))
                throw new InvalidDataException($"Unreferenced quest QuestConfig/{quest.Key}.");

        void Check(string flag,string origin)
        {
            if (!Conditions.ContainsKey(flag)) throw new InvalidDataException($"Unknown story flag {flag} in {origin}.");
        }
        foreach (var town in World.Towns)
        {
            string flag=Extra.TownDetails[town.Key].Flag;
            if (flag.Length!=0) Check(flag,"TownConfig/"+town.Key+".unlockFlag");
            foreach (var note in town.Notes)
                foreach (string name in note.Flags) Check(name,"TownNarrative/"+note.Id);
        }
        foreach (var (id,door) in Extra.Doors)
            if (door.Flag.Length!=0) Check(door.Flag,"TownConfig/"+id+".requireFlag");
        foreach (var day in Guild.Calendar)
            if (day.Gate!=null) Check(day.Gate,"CalendarEvents/"+day.Key);
    }

    private void BindPages(string scene,Dialogue[] pages)
    {
        for (int i=0;i<pages.Length;i++)
        {
            var page=pages[i];
            if (page.After is not string text || Commands.ContainsKey(text)) continue;
            var commands=new List<Action<Adventure>>();
            Commands.Add(text,commands);
            var parts=text.Split('|');
            string origin=$"{scene}, page {i+1}";
            if (parts.Length%2!=0 || parts.Length>64)
                throw new InvalidDataException($"Expected 1 to 32 action pairs at {origin}.");
            for (int j=0;j<parts.Length;j+=2)
            {
                string op=parts[j], id=parts[j+1];
                InvalidDataException Invalid() => new($"Invalid story action {op}|{id} at {origin}.");
                if (!Regex.IsMatch(id,@"^[A-Za-z0-9_-]{1,96}$",RegexOptions.NonBacktracking)) throw Invalid();
                Action<Adventure> run;
                switch (op)
                {
                    case "set_flag":
                    case "unlock_zone":
                        if (op=="unlock_zone" && !World.Regions.Any(r=>r.Key==id)) throw Invalid();
                        string flag=op=="unlock_zone" ? "zone_"+id+"_unlocked" : id;
                        if (ScriptFlags.Add(flag) && !Conditions.TryAdd(flag,a=>a.P.Story.Flags.Contains(flag)))
                            throw new InvalidDataException($"Reserved story flag {flag} at {origin}.");
                        run=a=>a.P.Story.Flags.Add(flag);
                        break;
                    case "set_quest":
                        if (!World.Quests.Concat(Extra.Requests).Any(q=>q.Key==id)) throw Invalid();
                        ScriptQuests.Add(id);
                        run=a=>{a.P.Story.Quest=id; a.P.Story.AssignedAt=a.S.Level;};
                        break;
                    case "give_item":
                        var items=World.Weapons.Select((weapon,index)=>(weapon,index))
                            .Where(item=>item.weapon.Key==id || item.weapon.Id==id).ToArray();
                        if (items.Length!=1) throw Invalid();
                        int tier=items[0].index+1;
                        run=a=>a.EquipGift(tier);
                        break;
                    case "achieve":
                        var awards=Awards.Where(x=>x.Id==id || x.Key==id).ToArray();
                        if (awards.Length!=1) throw Invalid();
                        string key=awards[0].Key;
                        ScriptAwards.Add(key);
                        run=a=>a.P.Story.Awards.Add(key);
                        break;
                    default: throw Invalid();
                }
                commands.Add(run);
            }
        }
    }
}

public sealed partial class Adventure
{
    internal static void BindConditions(Chapter chapter)
    {
        var rules=chapter.Conditions;
        foreach (var (name,test) in FlagRules) rules.Add(name,test);
        void Register(string key, Func<Adventure,bool> rule)
        {
            if (!rules.TryAdd(key,rule)) throw new InvalidDataException($"Duplicate location or character flag {key}.");
        }
        foreach (var area in chapter.World.Regions)
        {
            Register(area.Key+"_entered",a=>a.P.Entered.Contains(area.Key));
            Register(area.Key+"_cleared",a=>a.Cleared(area));
        }
        foreach (var town in chapter.World.Towns.Skip(4))
            Register(town.Key+"_unlocked",a=>a.Known("travel_"+town.Key));
        foreach (var npc in chapter.Guild.Residents)
        {
            string flag="met_"+npc.Key;
            chapter.Meetings.Add(flag);
            // Several meetings have dedicated cutscenes in the published story.
            if (!rules.ContainsKey(flag)) rules.Add(flag,a=>a.Relation(npc.Key) is {Talked:true} or {Affection:>0});
        }
        foreach (var ally in chapter.Guild.Companions)
            Register(ally.Key+"_joined",a=>a.Joined(ally.Key));
        foreach (var enemy in chapter.Foes.Where(f=>f.Boss))
        {
            string flag="defeated_"+enemy.Key;
            if (!rules.ContainsKey(flag)) rules.Add(flag,a=>a.Defeated(enemy.Key));
        }
    }

    internal void EquipGift(int tier)
    {
        WearWeapon(tier);
        RecordEvent($"获赠并装备了{WeaponName}。");
    }

    private void ValidateStory(string file)
    {
        var story=P.Story;
        if (!story.Flags.IsSubsetOf(Data.ScriptFlags) || !story.Awards.IsSubsetOf(Data.ScriptAwards) ||
            (story.Quest.Length==0 ? story.AssignedAt!=0 :
                !Data.ScriptQuests.Contains(story.Quest) || story.AssignedAt<1 || story.AssignedAt>S.Level))
            throw new InvalidDataException($"Invalid story actions in {file}.");
    }
}
