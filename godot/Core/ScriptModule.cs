using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace DragonRidge;

public sealed record ScriptSource(string Id,string Code)
{
    internal static ScriptSource Read(string id,string full,string language)
    {
        using var input=File.OpenRead(full);
        if (input.Length is 0 or >65536)
            throw new InvalidDataException($"Expected 1 to 65536 bytes of {language} source in {full}.");
        byte[] bytes=new byte[input.Length];
        input.ReadExactly(bytes);
        string code;
        try { code=new UTF8Encoding(false,true).GetString(bytes); }
        catch (DecoderFallbackException e) { throw new InvalidDataException($"Expected UTF-8 {language} text in {full}.",e); }
        code=code.TrimStart('\uFEFF').ReplaceLineEndings("\n");
        if (code.Contains('\0')) throw new InvalidDataException($"{language} requires text, found a null byte in {full}.");
        return new(id,code);
    }
}

internal sealed record NodeLibrary(NativePlugin Plugin,JsonElement Exports);

internal sealed class ScriptModule
{
    internal string Id { get; }
    internal HashSet<string> Hooks { get; } = [];
    internal Dictionary<string,string> Actions { get; } = [];
    internal Dictionary<string,int> Variables { get; } = [];
    internal string Slot(string name) => Id+"/"+name;
    private readonly Func<string,Dictionary<string,object>,List<ScriptEntry>> _run;

    internal ScriptModule(ScriptSource file,Dictionary<string,NativePlugin> plugins,Dictionary<string,NodeLibrary> libraries)
    {
        Id=file.Id;
        string language;
        try
        {
            switch (Path.GetExtension(Id).ToLowerInvariant())
            {
                case ".lua":
                    language="Lua";
                    _run=(hook,context)=>new LuaMachine().Run(Id,file.Code,hook,context);
                    break;
                case ".js":
                    language="JavaScript";
                    _run=new JavaScriptMachine(file,libraries).Run;
                    break;
                case ".dll" or ".node" when plugins.TryGetValue(Id,out var plugin) && file.Code==plugin.Signature:
                    language="native";
                    _run=plugin.Run;
                    break;
                default:
                    throw new InvalidDataException("Unsupported script or unapproved plugin.");
            }
            foreach (var entry in _run("load",[]))
            {
                switch (entry.Op)
                {
                    case "hook": Hooks.Add(entry.Key); break;
                    case "define" when Actions.TryAdd(entry.Key,entry.Value): break;
                    case "var" when Variables.TryAdd(entry.Key,int.Parse(entry.Value,CultureInfo.InvariantCulture)): break;
                    default: throw new InvalidDataException($"Unexpected or duplicate registration {entry.Op} {entry.Key}.");
                }
            }
            if (Hooks.Count==0) throw new InvalidDataException($"No {language} event handlers registered.");
        }
        catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            throw new ScriptFault($"Lua {Id} / load: Cannot start Lua 5.4. {error.Message}",error);
        }
        catch (InvalidDataException error)
        {
            throw new ScriptFault($"{Id} / load — {error.Message}",error);
        }
    }

    internal List<ScriptEntry> Call(string hook,Dictionary<string,object> context)
    {
        string json=JsonSerializer.Serialize(context);
        if (json.Length>131072) throw new InvalidDataException("Event context exceeds 128 KiB.");
        context.Add("json",json);
        return _run(hook,context);
    }
}

public sealed partial record Chapter
{
    internal Dictionary<string,List<ScriptModule>> Subscribers { get; } = [];
    internal HashSet<string> Variables { get; } = [];
    private void BindScripts(Dictionary<string,NativePlugin> plugins)
    {
        // Imported libraries participate in the save identity but do not
        // receive events on their own. Resolve them only after all approvals.
        var libraries=plugins.Values.Where(p=>p.ImportName!=null)
            .GroupBy(p=>p.Identity.IsPage ? p.Identity.Id.Split('/')[0]+"/web" : p.Identity.Id)
            .ToDictionary(group=>group.Key,group=>new NodeLibrary(group.First(),group.First().Exports(group.ToArray())));
        foreach (var file in Extra.Scripts)
        {
            if (plugins.TryGetValue(file.Id,out var plugin) && plugin.ImportName!=null) continue;
            var script=new ScriptModule(file,plugins,libraries);
            foreach (var (name,text) in script.Actions) BindActions(text,script.Id+" / "+name);
            foreach (var name in script.Variables.Keys) Variables.Add(script.Slot(name));
            foreach (var hook in script.Hooks)
            {
                if (!Subscribers.TryGetValue(hook,out var group)) Subscribers.Add(hook,group=[]);
                group.Add(script);
            }
        }
    }
}

// A fault identifies the script and event even when other tables are loaded.
// At runtime it stops the current command before the UI can commit its result.
public sealed class ScriptFault(string message,Exception? cause=null) : IOException(message,cause);

public sealed partial class Adventure
{
    private bool _preview;

    private string Dispatch(string name,string node="",string kind="",string item="",int price=0,
        string outcome="",int phase=0,string intent="",string[]? allowedMoves=null)
    {
        if (!Data.Subscribers.TryGetValue(name,out var modules)) return intent;
        var effects=new List<Action<Adventure>>();
        long balance=S.Gold;
        string selected=intent;
        // Script rolls have their own serialized stream. The first event uses the
        // current campaign seed without consuming a combat or exploration roll.
        uint seed=P.Story.LuaSeed is uint saved ? saved : S.Seed;
        var flags=Data.Conditions.Keys.Where(Flag).ToDictionary(k=>k,_=>(object)true);
        foreach (var module in modules)
        {
            try
            {
                seed=NextSeed(seed);
                var context=new Dictionary<string,object>
                {
                    ["event"]=name, ["preview"]=_preview, ["level"]=S.Level, ["hp"]=S.Health, ["maxHp"]=MaxHealth,
                    ["gold"]=S.Gold, ["potions"]=S.Potions, ["wins"]=S.Wins, ["week"]=S.Week,
                    ["cycle"]=L.Cycle, ["classic"]=L.Classic, ["region"]=P.Region,
                    ["flags"]=flags, ["town"]=Town.Key, ["quest"]=P.Story.Quest, ["kills"]=L.Kills,
                    ["seed"]=unchecked((int)seed), ["party"]=G.Lineup.ToDictionary(p=>p.Key,p=>(object)(p.Value ? "front" : "back")),
                    ["vars"]=module.Variables.ToDictionary(p=>p.Key,p=>(object)(
                        P.Story.Variables is { } values && values.TryGetValue(module.Slot(p.Key),out int n) ? n : p.Value))
                };
                if (S.Fight is { } battle)
                {
                    context["enemyKey"]=Foe.Key;
                    context["enemyHp"]=battle.Health;
                    context["enemyMaxHp"]=Foe.Hp;
                    context["energy"]=battle.Energy;
                    context["round"]=name is "onBattleEnd" or "onLevelUp" or "onDeath" ? Effects.TotalRounds : Round;
                    context["shield"]=Team.Shield;
                    context["poison"]=battle.Poison;
                    context["burn"]=Dragon.Burn;
                    context["erosion"]=MarksOn("hero");
                    context["afraid"]=Dragon.Afraid;
                    context["stun"]=Effects.Stun;
                    context["heroFront"]=HeroFront;
                    context["partyHp"]=Team.Allies.ToDictionary(p=>p.Key,p=>(object)p.Value.Hp);
                    context["phase"]=phase;
                    context["templateKey"]=Data.Foes[battle.Monster].Key;
                    context["guards"]=Dragon.Guards.Count;
                    if (CustomBoss)
                    {
                        context["phaseTurn"]=Clock.Turn;
                        context["barrier"]=Clock.Barrier;
                        context["reinforcements"]=Clock.Reserves;
                        context["mechanic"]="pattern";
                    }
                    else if (SpecialDuel)
                    {
                        context["phaseTurn"]=Effects.SpecialTurn;
                        context["mechanic"]=DragonDuel ? "netharion" : "mordred";
                    }
                }
                if (name=="onStoryNode")
                {
                    string[] parts=node.Split('/');
                    context["storyKey"]=parts.Length==3 ? parts[1] : node;
                    context["nodeKey"]=parts[^1];
                    context["nodeType"]=kind;
                }
                if (name=="onItemBuy")
                {
                    context["itemKey"]=item;
                    context["price"]=price;
                }
                if (name=="onBattleEnd") context["outcome"]=outcome;
                if (name=="onBossTurn") context["intent"]=selected;
                foreach (var entry in module.Call(name,context))
                {
                    var (op,key,value)=entry;
                    int Number() => int.Parse(value,CultureInfo.InvariantCulture);
                    switch(op)
                    {
                        case "run" when module.Actions.TryGetValue(key,out var text):
                            var command=Data.Commands[text];
                            balance+=command.Gold;
                            effects.AddRange(command.Actions);
                            break;
                        case "set" when module.Variables.ContainsKey(key):
                            string slot=module.Slot(key);
                            int number=Number();
                            effects.Add(a=>(a.P.Story.Variables ??= [])[slot]=number);
                            break;
                        case "gold" or "heal" when Number() is >=1 and <=99999:
                            int amount=Number();
                            if (op=="gold") balance+=amount;
                            effects.Add(a=>a.Reward(op=="gold" ? "give_gold" : "heal",amount));
                            break;
                        case "energy" when name is "onBattleStart" or "onBossPhase" or "onTurnStart" or "onBossTurn"
                            && Math.Abs(Number())<=Rules.EnergyMax:
                            int change=Number();
                            effects.Add(a=>a.Battle.Energy=Math.Clamp(a.Battle.Energy+change,0,a.Rules.EnergyMax));
                            break;
                        case "intent" when allowedMoves!=null && allowedMoves.Contains(key):
                            selected=key;
                            break;
                        default:
                            throw new InvalidDataException($"Invalid operation {op} {key} {value}.");
                    }
                }
                if (balance>int.MaxValue) throw new InvalidDataException("Gold rewards exceed the save limit.");
            }
            catch (InvalidDataException error)
            {
                throw new ScriptFault($"{module.Id} / {name} — {error.Message}",error);
            }
        }
        // All scripts see the same event snapshot. Do not grant a partial
        // reward if a later subscriber fails or returns an invalid command.
        foreach (var apply in effects) apply(this);
        P.Story.LuaSeed=seed;
        return selected;
    }
}
