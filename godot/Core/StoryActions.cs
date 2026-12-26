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
    public HashSet<string> Learned { get; set; } = [];
    public string Quest { get; set; } = "";
    public int AssignedAt { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public GraphState? Graph { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string,int>? Variables { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public uint? LuaSeed { get; set; }
    internal bool Used => LuaSeed.HasValue || Variables!=null || Learned.Count!=0 || Graph!=null || Flags.Count!=0 || Awards.Count!=0 || Quest.Length!=0;
}

internal sealed record StoryProgram(string Origin, int Gold, List<Action<Adventure>> Actions)
{
    internal void Apply(Adventure game)
    {
        if (Gold>int.MaxValue-game.S.Gold)
            throw new ScriptFault($"Gold reward at {Origin} exceeds the save limit.");
        foreach (var run in Actions) run(game);
    }
}

public sealed partial record Chapter
{
    internal Dictionary<string,StoryProgram> Commands { get; } = [];
    internal Dictionary<string,Func<Adventure,bool>> Conditions { get; } = [];
    internal HashSet<string> ScriptFlags { get; } = [];
    private readonly Dictionary<string,string> _clearedFlags=[];
    internal HashSet<string> ScriptAwards { get; } = [];
    internal HashSet<string> ScriptQuests { get; } = [];
    internal HashSet<string> Meetings { get; } = [];

    // Resolve references only once, after the complete set of winning mod rows
    // and graph edits is known. Each running game owns its own progress.
    private void BindStory(Dictionary<string,NativePlugin> plugins)
    {
        Adventure.BindConditions(this);
        BindScripts(plugins);
        foreach (var (key,scene) in World.Scenes) BindPages(key,scene.Lines);
        BindPages("Opening",Opening);
        BindPages("Forest",Forest);
        BindPages("Growth",Growth);
        foreach (var (key,step) in Extra.Graphs)
            if (step.Type=="action") BindActions(step.Value,key);
        foreach (var (id,boss) in Extra.Bosses)
        {
            foreach (var phase in boss.Phases)
                if (phase.Action!="") BindActions(phase.Action,$"BossConfig/{id}, {phase.Name}");
            foreach (var (move,skill) in boss.Moves)
                if (skill.Action!="") BindActions(skill.Action,$"BossConfig/{id}, {move}");
        }
        foreach (var (name,source) in _clearedFlags)
            if (!ScriptFlags.Contains(name))
                throw new InvalidDataException($"Unknown or reserved clear_flag {name} at {source}.");
        BindGraphs();
        BindArts();
        foreach (var (trigger,part) in Extra.Interludes) part.Bind(trigger,this);
        var assigned=Extra.Leads.Values.Concat(Extra.Links.Values).Concat(ScriptQuests).ToHashSet();
        foreach (var quest in Extra.Requests)
            if (!assigned.Contains(quest.Key))
                throw new InvalidDataException($"Unreferenced quest QuestConfig/{quest.Key}.");

        void Check(string flag,string origin)
        {
            if (!Conditions.ContainsKey(flag)) throw new InvalidDataException($"Unknown story flag {flag} in {origin}.");
        }
        foreach (var (id,ai) in Extra.Mechanics)
            if (ai.Kind=="mordred") Check(ai.TrustFlag,"BossConfig/"+id+".trustFlag");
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
            if (pages[i].After is string text) BindActions(text,$"{scene}, page {i+1}");
    }

    private void BindActions(string text,string origin)
    {
        if (Commands.ContainsKey(text)) return;
        Action<Adventure> Grant(string flag)
        {
            if (ScriptFlags.Add(flag))
            {
                if (Conditions.TryGetValue(flag,out var original))
                {
                    if (!CustomMain) throw new InvalidDataException($"Reserved story flag {flag} at {origin}.");
                    Conditions[flag]=a=>a.P.Story.Flags.Contains(flag) || original(a);
                }
                else Conditions.Add(flag,a=>a.P.Story.Flags.Contains(flag));
            }
            return a=>a.P.Story.Flags.Add(flag);
        }
        var commands=new List<Action<Adventure>>();
        int gold=0;
        var parts=text.Split('|');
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
                // StoryEngine.executeAction consumes this reserved argument
                // without displaying a page or changing the dialogue cursor.
                case "set_dialogue":
                    continue;
                case "set_flag":
                case "unlock_zone":
                    if (op=="unlock_zone" && !World.Regions.Any(r=>r.Key==id)) throw Invalid();
                    string flag=op=="unlock_zone" ? "zone_"+id+"_unlocked" : id;
                    run=Grant(flag);
                    break;
                case "unlock_companion":
                    if (!Guild.Companions.Any(c=>c.Key==id)) throw Invalid();
                    run=Grant("companion_"+id+"_unlocked");
                    break;
                case "clear_flag":
                    _clearedFlags.TryAdd(id,origin);
                    run=a=>a.P.Story.Flags.Remove(id);
                    break;
                case "set_quest" or "clear_quest":
                    if (!World.Quests.Concat(Extra.Requests).Any(q=>q.Key==id)) throw Invalid();
                    if (op=="set_quest")
                    {
                        ScriptQuests.Add(id);
                        run=a=>{a.P.Story.Quest=id; a.P.Story.AssignedAt=a.S.Level;};
                    }
                    else run=a=>
                    {
                        if (a.P.Story.Quest==id)
                        {
                            a.P.Story.Quest="";
                            a.P.Story.AssignedAt=0;
                        }
                    };
                    break;
                case "learn_skill":
                    if (!Extra.Arts.TryGetValue(id,out var skill)) throw Invalid();
                    Lessons.Add(id);
                    run=a=>a.LearnArt(skill);
                    break;
                case "give_item" when id=="item_hero_medallion":
                    run=Grant("item_hero_medallion");
                    break;
                case "give_item":
                    if (id is "consumable_potion" or "health_potion")
                    {
                        run=a=>a.GivePotion();
                        break;
                    }
                    var items=World.Weapons.Select((gear,index)=>(gear,tier:index+1,weapon:true))
                        .Concat(World.Armor.Select((gear,index)=>(gear,tier:index+1,weapon:false)))
                        .Where(item=>item.gear.Key==id || item.gear.Id==id).ToArray();
                    if (items.Length!=1) throw Invalid();
                    var item=items[0];
                    run=a=>a.EquipGift(item.tier,item.weapon);
                    break;
                case "give_gold":
                case "heal":
                    if (!int.TryParse(id,System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,
                        out int amount) || amount is <1 or >99999) throw Invalid();
                    if (op=="give_gold") gold+=amount;
                    run=a=>a.Reward(op,amount);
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
        Commands.Add(text,new StoryProgram(origin,gold,commands));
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

    internal void LearnArt(ModArt art)
    {
        if (P.Story.Learned.Add(art.Key)) RecordEvent($"习得战技「{art.Name}」。");
    }

    internal void Reward(string op,int amount)
    {
        if (op=="give_gold")
        {
            S.Gold=checked(S.Gold+amount);
            RecordEvent($"获得 {amount} 金币。");
        }
        else RecordEvent($"恢复 {Heal(amount)} 点生命。");
    }

    internal void GivePotion()
    {
        if (S.Potions==Data.PotionLimit) RecordEvent("药水已满，无法再收下药水。");
        else
        {
            S.Potions++;
            RecordEvent("获得一瓶治疗药水。");
        }
    }

    internal void EquipGift(int tier,bool weapon)
    {
        if (weapon) WearWeapon(tier);
        else P.Armor=tier;
        RecordEvent($"获赠并装备了{(weapon ? WeaponName : ArmorName)}。");
    }

    private void ValidateStory(string file)
    {
        ValidateGraph(file);
        var story=P.Story;
        if (story.LuaSeed.HasValue && Data.Extra.Scripts.Length==0 ||
            story.Variables is { } vars && (story.LuaSeed==null || vars.Count==0 || vars.Any(p=>!Data.Variables.Contains(p.Key) || p.Value is <-1000000000 or >1000000000)))
            throw new InvalidDataException($"Invalid script state in {file}.");
        bool available=S.Original==null ? story.Learned.IsSubsetOf(Data.Lessons) :
            story.Learned.All(k=>k!=null && Data.Extra.Arts.ContainsKey(k));
        if (!available || !story.Flags.IsSubsetOf(Data.ScriptFlags) || !story.Awards.IsSubsetOf(Data.ScriptAwards) ||
            (story.Quest.Length==0 ? story.AssignedAt!=0 :
                !Data.ScriptQuests.Contains(story.Quest) || story.AssignedAt<1 || story.AssignedAt>S.Level))
            throw new InvalidDataException($"Invalid story actions in {file}.");
    }
}
