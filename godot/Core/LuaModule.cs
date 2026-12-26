using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace DragonRidge;

public sealed record LuaSource(string Id,string Code);

internal sealed class LuaModule(LuaSource file)
{
    internal string Id => file.Id;
    internal HashSet<string> Hooks { get; } = [];
    internal Dictionary<string,string> Actions { get; } = [];
    internal Dictionary<string,int> Variables { get; } = [];
    internal string Slot(string name) => Id+"/"+name;

    internal static LuaSource Read(string root,string name,string path)
    {
        string full=ExtensionFiles.Child(root,"lua/"+path);
        if (new FileInfo(full).Length is 0 or >65536)
            throw new InvalidDataException($"Expected 1 to 65536 bytes of Lua source in {full}.");
        string code;
        try { code=new UTF8Encoding(false,true).GetString(File.ReadAllBytes(full)); }
        catch (DecoderFallbackException e) { throw new InvalidDataException($"Expected UTF-8 Lua text in {full}.",e); }
        code=code.TrimStart('\uFEFF').ReplaceLineEndings("\n");
        if (code.Contains('\0')) throw new InvalidDataException($"Lua requires text, found a null byte in {full}.");
        return new(name+"/lua/"+path,code);
    }

    internal void Load()
    {
        foreach (var entry in new LuaMachine().Run(Id,file.Code,"load",[]))
        {
            switch (entry.Op)
            {
                case "hook": Hooks.Add(entry.Key); break;
                case "define": Actions.Add(entry.Key,entry.Value); break;
                case "var": Variables.Add(entry.Key,int.Parse(entry.Value,CultureInfo.InvariantCulture)); break;
                default: throw new InvalidDataException($"Unexpected Lua registration {entry.Op} in {Id}.");
            }
        }
        if (Hooks.Count==0) throw new ScriptFault($"Lua {Id} / load: No Lua event handlers registered.");
    }

    internal List<LuaMachine.Entry> Call(string hook,Dictionary<string,object> context)
    {
        string json=JsonSerializer.Serialize(context);
        if (json.Length>131072) throw new InvalidDataException($"Lua {Id} / {hook} context exceeds 128 KiB.");
        context.Add("json",json);
        return new LuaMachine().Run(Id,file.Code,hook,context);
    }
}

public sealed partial record Chapter
{
    internal Dictionary<string,List<LuaModule>> Subscribers { get; } = [];
    internal HashSet<string> Variables { get; } = [];
    private void BindLua()
    {
        foreach (var file in Extra.Scripts)
        {
            var script=new LuaModule(file);
            try { script.Load(); }
            catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
            {
                throw new ScriptFault($"Lua {file.Id} / load: Cannot start Lua 5.4. {error.Message}",error);
            }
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

// A Lua fault identifies the script and event even when other tables are loaded.
// At runtime it stops the current command before the UI can commit its result.
public sealed class ScriptFault(string message,Exception? cause=null) : IOException(message,cause);

public sealed partial class Adventure
{
    private string Dispatch(string name,string node="",string kind="",string item="",int price=0,
        string outcome="",int phase=0,string intent="",string[]? allowedMoves=null)
    {
        if (!Data.Subscribers.TryGetValue(name,out var modules)) return intent;
        var effects=new List<Action<Adventure>>();
        long balance=S.Gold;
        string selected=intent;
        // Lua rolls have their own serialized stream. The first event uses the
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
                    ["event"]=name, ["level"]=S.Level, ["hp"]=S.Health, ["maxHp"]=MaxHealth,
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
