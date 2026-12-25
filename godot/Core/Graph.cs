using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json.Serialization;

namespace DragonRidge;

public sealed record StoryOption(string Text,bool Enabled);
public sealed record StoryLaunch(string Id,string Title,bool Enabled,bool Completed,bool Repeat);
public sealed record GraphChoice(string Text,string Next,string Condition)
{
    internal Func<Adventure,bool> Allows { get; set; } = null!;
}
public sealed record GraphStep(string Type,string Next,string Other,string Escape,string Value,GraphChoice[] Choices,
    int Duration,string BattleArt)
{
    internal Func<Adventure,bool> Test { get; set; } = null!;
    internal int Monster { get; set; }
    internal IEnumerable<string> Links => Choices.Select(c=>c.Next).Concat([Next,Other,Escape]).Where(s=>s.Length>0);
    internal bool Page => Type is "dialogue" or "cutscene" or "branch";
}
public sealed record GraphHook(string Title,string Start,string When,string Condition,bool Repeat,string[] After)
{
    internal Func<Adventure,bool> Allows { get; set; } = null!;
    internal string Trigger { get; set; } = "";
    internal string DefeatedEnemy { get; set; } = "";
}

// A scripted battle runs before the waiting encounter. Keep its chosen lineup
// and queue so that victory, retreat and reload never draw a different group.
public sealed record ScriptFight(string Node,string[] Queue,Stage Resume,int[] Formation,int Group);
public sealed class GraphState
{
    public HashSet<string> Started { get; set; } = [];
    public HashSet<string> Signals { get; set; } = [];
    public string DefeatedEnemy { get; set; } = "";
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public ScriptFight? Fight { get; set; }
}

public sealed partial record Chapter
{
    internal Dictionary<string,List<string>> Triggers { get; } = [];
    internal Dictionary<string,Func<Adventure,bool>> Signals { get; } = [];

    // Legacy IDs have their own stats. Compare their narrative identities only
    // for encounter triggers and for the victory already earned by the player.
    internal static string EncounterKey(string id) => id switch
    {
        "enemy_slime"=>"shadow_slime", "enemy_boar"=>"forest_boar",
        "enemy_goblin_scout"=>"goblin_scout", "enemy_goblin_warrior"=>"goblin_warrior",
        "enemy_skeleton"=>"skeleton_guard", "enemy_dark_mage"=>"dark_mage",
        "enemy_dark_knight"=>"shadow_knight", "enemy_dragon_boss"=>"netharion",
        "enemy_fire_lizard"=>"fire_lizard", _=>id
    };

    private int GraphEnemy(string id,string origin)
    {
        int index=Array.FindIndex(Foes,f=>f.Key==id);
        if (index<0) throw new InvalidDataException($"Unknown enemy {id} at {origin}.");
        return index;
    }

    private string NormalizeTrigger(GraphHook hook,string origin)
    {
        string when=hook.When;
        var parts=when.Split('|');
        switch (parts)
        {
            case ["manual"] or ["game_start"] or ["inn_rest"] or ["linked"]: return when;
            case ["zone_enter",_] or ["zone_enter",_,"first" or "repeat"]
                when World.Regions.Any(r=>r.Key==parts[1]): return when;
            case ["scene_end",var scene] when scene is "Opening" or "Forest" ||
                World.Scenes.ContainsKey(scene) && !Extra.Graphs.ContainsKey(scene) || Guild.Scenes.ContainsKey(scene):
                return when;
            case ["town_enter",var town] when World.Towns.Any(t=>t.Key==town): return when;
            case ["level_up",var n] when int.TryParse(n,NumberStyles.None,CultureInfo.InvariantCulture,out int level)
                && level is >=1 and <=9999: return "level_up|"+level;
            case ["enemy_encounter" or "enemy_defeated",var id]:
                if (!Foes.Any(f=>EncounterKey(f.Key)==EncounterKey(id)))
                    throw new InvalidDataException($"Unknown enemy {id} at {origin}.");
                hook.DefeatedEnemy=EncounterKey(id);
                return parts[0]+"|"+hook.DefeatedEnemy;
            case ["item_purchased",var item]:
                if (item is "consumable_potion" or "health_potion") return "item_purchased|consumable_potion";
                var gear=World.Weapons.Concat(World.Armor).Where(w=>w.Id==item || w.Key==item).ToArray();
                if (gear.Length==1) return "item_purchased|"+gear[0].Id;
                break;
            case ["flag_set",var flag] when Conditions.ContainsKey(flag):
                Signals.TryAdd(when,a=>a.Flag(flag));
                return when;
            case ["achievement",var key]:
                var awards=Awards.Where(x=>x.Id==key || x.Key==key).ToArray();
                if (awards.Length!=1) break;
                var award=awards[0];
                string token="achievement|"+award.Key;
                Signals.TryAdd(token,a=>a.P.Story.Awards.Contains(award.Key) || award.Reached(a,a.L.Kills));
                return token;
        }
        throw new InvalidDataException($"Invalid triggerType {when} in {origin}.");
    }

    private void BindGraphs()
    {
        var steps=Extra.Graphs;
        foreach (var (key,hook) in Extra.Hooks)
        {
            hook.Trigger=NormalizeTrigger(hook,key);
            hook.Allows=ScenarioGate.Predicate(hook.Condition,key,this,false,hook.Trigger!="manual");
            foreach (string trigger in hook.After.Select(id=>"scene_end|"+id).Append(hook.Trigger).Distinct())
            {
                if (!Triggers.TryGetValue(trigger,out var group)) Triggers.Add(trigger,group=[]);
                group.Add(key);
            }
        }
        foreach (var (key,step) in steps)
        {
            foreach (var target in step.Links)
                if (!steps.ContainsKey(target)) throw new InvalidDataException($"Missing node {target} from {key}.");
            if (step.Type=="condition") step.Test=ScenarioGate.Predicate(step.Value,key,this,false);
            if (step.Type=="battle") step.Monster=GraphEnemy(step.Value,key);
            foreach (var choice in step.Choices) choice.Allows=ScenarioGate.Predicate(choice.Condition,key,this,false,false);
        }
        // Reject orphan nodes, including disconnected subgraphs with their own cycles.
        var pending=new Stack<string>(Extra.Hooks.Values.Where(h=>h.Trigger!="linked" || h.After.Length>0).Select(h=>h.Start));
        var reached=new HashSet<string>();
        while (pending.TryPop(out string? id))
            if (reached.Add(id))
                foreach (string edge in steps[id].Links) pending.Push(edge);
        foreach (string id in steps.Keys)
            if (!reached.Contains(id)) throw new InvalidDataException($"Unreachable story node {id}.");

        // Dialogue and choices can loop. Automatic execution between two
        // player inputs must terminate on every path, including nextStory.
        var automatic=steps.Where(p=>!p.Value.Page && p.Value.Type!="battle").ToDictionary(p=>p.Key,p=>p.Value);
        var indegree=automatic.Keys.ToDictionary(k=>k,_=>0);
        foreach (var node in automatic.Values)
            foreach (string edge in node.Links.Where(automatic.ContainsKey)) indegree[edge]++;
        pending=new Stack<string>(indegree.Where(p=>p.Value==0).Select(p=>p.Key));
        while (pending.TryPop(out var id))
            foreach (string edge in automatic[id].Links.Where(automatic.ContainsKey))
                if (--indegree[edge]==0) pending.Push(edge);
        foreach (var (key,count) in indegree)
            if (count>0) throw new InvalidDataException($"Automatic story cycle at {key}.");

        // Every route needs a way out, including branches with optional locked choices.
        var parents=steps.Keys.ToDictionary(k=>k,_=>new List<string>());
        pending.Clear();
        foreach (var (id,step) in steps)
        {
            if (step.Type is "dialogue" or "cutscene" or "end" && step.Next.Length==0) pending.Push(id);
            var edges=step.Type=="branch" ? step.Choices.Where(c=>c.Condition=="").Select(c=>c.Next) : step.Links;
            foreach (var edge in edges) parents[edge].Add(id);
        }
        while (pending.TryPop(out var id))
            if (reached.Remove(id))
                foreach (var parent in parents[id]) pending.Push(parent);
        if (reached.Count>0) throw new InvalidDataException($"No exit from story node {reached.First()}.");
    }
}

public sealed partial class Adventure
{
    private GraphState Script => P.Story.Graph ??= new GraphState();
    private bool CanLaunch(string key,GraphHook hook) =>
        (hook.Repeat || P.Story.Graph is not { } state || !state.Started.Contains(key)) && hook.Allows(this);

    public StoryLaunch[] ManualStories => Data.Extra.Hooks.Where(p=>p.Value.Trigger=="manual")
        .Select(p=>new StoryLaunch(p.Key,p.Value.Title,CanLaunch(p.Key,p.Value),
            P.Story.Graph is { } state && state.Started.Contains(p.Key),p.Value.Repeat)).ToArray();

    public void StartStory(string id)
    {
        if (S.Stage!=Stage.Village || !Data.Extra.Hooks.TryGetValue(id,out var hook) || hook.Trigger!="manual" || !CanLaunch(id,hook))
            throw new InvalidOperationException($"Story is not available: {id}.");
        P.Queue.Add(id);
        PlayQueue(Stage.Village);
    }

    public bool StoryBranch => S.Stage==Stage.Story && Data.Extra.Graphs.TryGetValue(CurrentScene,out var step)
        && step.Type=="branch" && S.Page+1==Pages.Length;
    public StoryOption[] StoryChoices => Data.Extra.Graphs[CurrentScene].Choices
        .Select(o=>new StoryOption(o.Text,o.Allows(this))).ToArray();

    public void PickStoryChoice(int index)
    {
        if (!StoryBranch) throw new InvalidOperationException("No story choice pending.");
        var options=Data.Extra.Graphs[CurrentScene].Choices;
        if (index<0 || index>=options.Length || !options[index].Allows(this))
            throw new InvalidOperationException("Choice is locked.");
        var option=options[index];
        RecordEvent($"{Scene.Title} · {option.Text}");
        EndScene(option.Next);
    }

    public string BattlePlace => P.Story.Graph?.Fight is { } fight
        ? Data.Extra.Hooks["@"+fight.Node.Split('/')[1]].Title : Area.Name;
    public string BattleArt
    {
        get
        {
            if (P.Story.Graph?.Fight is not { } fight) return Area.Art;
            string art=Data.Extra.Graphs[fight.Node].BattleArt;
            return art=="Encounter" ? Area.Art : art;
        }
    }

    private void AfterScene(string scene)
    {
        if (Data.Triggers.TryGetValue("scene_end|"+scene,out var hooks)) P.Queue.InsertRange(0,hooks);
    }

    private void TriggerGraph(string trigger)
    {
        if (Data.Triggers.TryGetValue(trigger,out var hooks)) P.Queue.AddRange(hooks);
    }

    private void ObserveSignals()
    {
        foreach (var (key,met) in Data.Signals)
            if (!Script.Signals.Contains(key) && met(this))
            {
                Script.Signals.Add(key);
                TriggerGraph(key);
            }
    }

    // Resolve a queued hook only when it reaches the front. Earlier pages
    // can set flags that are referenced by its condition.
    private bool AdvanceGraph()
    {
        ObserveSignals();
        bool linked=false;
        while (P.Queue.Count>0)
        {
            ResolveInterludes();
            if (P.Queue.Count==0) break;
            string key=CurrentScene;
            if (Data.Extra.Hooks.TryGetValue(key,out var hook))
            {
                P.Queue.RemoveAt(0);
                if (CanLaunch(key,hook))
                {
                    Script.Started.Add(key);
                    if (!linked) Script.DefeatedEnemy=hook.DefeatedEnemy;
                    P.Queue.Insert(0,hook.Start);
                }
                else if (linked) Script.DefeatedEnemy="";
                linked=false;
                continue;
            }
            if (!Data.Extra.Graphs.TryGetValue(key,out var step) || step.Page) break;
            P.Queue.RemoveAt(0);
            string next=step.Next;
            switch (step.Type)
            {
                case "advance": break;
                case "condition": if (!step.Test(this)) next=step.Other; break;
                case "action":
                    foreach (var run in Data.Commands[step.Value]) run(this);
                    ObserveSignals();
                    break;
                case "battle":
                    // Encounter stories are delivered after victory, like StoryUI.flushQueue.
                    // Consume this encounter once, even if the story loops back here.
                    bool settled=Script.DefeatedEnemy==Chapter.EncounterKey(Data.Foes[step.Monster].Key);
                    Script.DefeatedEnemy="";
                    if (settled) break;
                    Script.Fight=new ScriptFight(key,P.Queue.ToArray(),P.Resume,P.Formation.ToArray(),
                        Effects.Line is { } line ? line.Group : -1);
                    P.Queue.Clear();
                    P.Formation.Clear();
                    P.Formation.Add(step.Monster);
                    P.Effects=new CombatState();
                    S.Visits++;
                    StartBattle();
                    return true;
                case "end":
                    linked=step.Value.Length>0;
                    if (linked) next=step.Value;
                    else Script.DefeatedEnemy="";
                    break;
                default: throw new InvalidDataException($"Unknown graph step at {key}.");
            }
            if (next.Length>0) P.Queue.Insert(0,next);
        }
        return false;
    }

    private void FinishScriptFight(ScriptFight fight,Report report)
    {
        var node=Data.Extra.Graphs[fight.Node];
        string link=report.Outcome switch
        {
            Outcome.Victory=>node.Next, Outcome.Defeat=>node.Other, Outcome.Escape=>node.Escape,
            _=>throw new InvalidDataException("Unknown battle result.")
        };
        if (report.Outcome==Outcome.Victory)
        {
            QueueVictories();
            ScheduleGrowth(report.NewLevel);
        }
        Script.Fight=null;
        if (report.Outcome==Outcome.Defeat) P.Queue.Add("revival");
        if (link.Length>0) P.Queue.Insert(0,link);
        P.Queue.AddRange(fight.Queue);
        P.Formation.AddRange(fight.Formation);
        P.Effects=new CombatState();
        if (fight.Group>=0) Effects.Line=new EnemyLine { Group=fight.Group };
        PlayQueue(fight.Resume);
    }

    private bool Queued(string id) => id!=null && (Map.Scenes.ContainsKey(id) || Data.Guild.Scenes.ContainsKey(id) ||
        Data.Extra.Interludes.ContainsKey(id) || Data.Extra.Graphs.ContainsKey(id) || Data.Extra.Hooks.ContainsKey(id));

    private void ValidateGraph(string file)
    {
        var invalid=new InvalidDataException($"Invalid custom story progress in {file}.");
        bool active=S.Stage==Stage.Story && Data.Extra.Graphs.ContainsKey(CurrentScene);
        if (P.Story.Graph is not { } state)
        {
            if (active || P.Read.Any(Data.Extra.Graphs.ContainsKey)) throw invalid;
            return;
        }
        if (state.Started.Any(k=>k==null || !Data.Extra.Hooks.ContainsKey(k)) ||
            state.Signals.Any(k=>k==null || !Data.Signals.ContainsKey(k))) throw invalid;
        var started=state.Started.Select(id=>id.Split('/')[0][1..]).ToHashSet();
        bool Started(string node)=>started.Contains(node.Split('/')[1]);
        if (active && !Started(CurrentScene) || P.Read.Any(k=>Data.Extra.Graphs.ContainsKey(k) && !Started(k))) throw invalid;
        if (state.DefeatedEnemy!="" && (!active || !P.Defeated.Any(i=>Chapter.EncounterKey(Data.Foes[i].Key)==state.DefeatedEnemy) ||
            !state.Started.Any(id=>Data.Extra.Hooks[id].DefeatedEnemy==state.DefeatedEnemy))) throw invalid;
        if (state.Fight is not { } f) return;
        if (S.Stage is not (Stage.Battle or Stage.Report) || f.Node==null || !Data.Extra.Graphs.TryGetValue(f.Node,out var node) ||
            node.Type!="battle" || !Started(f.Node) || f.Resume!=P.Resume ||
            f.Queue.Any(k=>!Queued(k) || Data.Extra.Graphs.ContainsKey(k)) || f.Formation.Any(i=>i<0 || i>=Data.Foes.Length) ||
            (f.Resume==Stage.Battle)!=(f.Formation.Length>0) || f.Group < -1 ||
            f.Group>=0 && (f.Group>=Area.Groups.Length || !UsesRanks(Area.Groups[f.Group]) || !Area.Groups[f.Group].Members.SequenceEqual(f.Formation)) ||
            f.Group==-1 && f.Resume==Stage.Battle &&
                !Area.Groups.Any(g=>!UsesRanks(g) && g.Members.SequenceEqual(f.Formation)) &&
                !(P.Region=="woods" && f.Formation is [var patrol] && PatrolRoster.Contains(patrol)) ||
            (S.Stage==Stage.Battle ? Battle.Monster : S.Report!.Monster)!=node.Monster &&
            !(Chapter.EncounterKey(Data.Foes[node.Monster].Key)=="netharion" && Effects.Phase==2 &&
              (S.Stage==Stage.Battle ? Battle.Monster : S.Report!.Monster)==LizardIndex))
            throw invalid;
    }
}
