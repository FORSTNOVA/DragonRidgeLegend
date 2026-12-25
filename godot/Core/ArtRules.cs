using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DragonRidge;

// Compiled by the mod loader. Battle resolution never interprets JSON or executes host code.
public sealed record ModArt(string Key,string Name,string Description,string Category,string Target,string Replaces,
    int Level,int Cooldown,int Cost,bool Once,bool StoryOnly,string Condition,string Effect,double Value)
{
    internal Func<Adventure,bool> Available { get; set; } = null!;
}

public sealed record StepTest(string Kind,double Value,string Key);
public sealed record ArtStep(string Op,double Value,int Count=1,int Min=0,int Max=0,double Pierce=0,
    bool Critical=false,double Chance=1,StepTest? When=null)
{
    internal bool Enemy => Op is "hit" or "bleed" or "poison" or "burn" or "shatter";
}
public sealed record ArtProgram(double Below,ArtStep[] Steps);

public sealed partial record Chapter
{
    internal Dictionary<string,ModArt> Upgrades { get; } = [];
    internal HashSet<string> Lessons { get; } = [];
    internal List<ModArt> Passives { get; } = [];
    internal bool HasBarrier { get; private set; }

    private void BindArts()
    {
        foreach (var (key,art) in Extra.Arts)
        {
            art.Available=ScenarioGate.Predicate(art.Condition,key,this,false,false);
            if (art.Category=="passive") Passives.Add(art);
            if (art.Category=="upgrade")
            {
                if (!Extra.Arts.TryGetValue(art.Replaces,out var parent) || parent.Category is not ("active" or "ultimate")
                    || art.Level<=parent.Level || !Upgrades.TryAdd(parent.Key,art))
                    throw new InvalidDataException($"Invalid skill upgrade {key} for {art.Replaces}.");
            }
            if (art.StoryOnly && !Lessons.Contains(key))
                throw new InvalidDataException($"Missing learn_skill action for {key}.");
        }
        foreach (var (key,program) in Extra.Programs)
        foreach (var step in program.Steps)
        {
            if (step.Op=="shield") HasBarrier=true;
            if (step.When is {Kind:"flag" or "not_flag"} gate && !Conditions.ContainsKey(gate.Key))
                throw new InvalidDataException($"Unknown story flag {gate.Key} in skill {key}.");
        }
    }
}
