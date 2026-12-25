using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json.Serialization;

namespace DragonRidge;

// Match the flag / not_flag / random pairs read by StoryEngine. A failed
// predicate stops evaluation before any later random draw can consume a turn.
public record ScenarioGate(string When,string Condition,bool Custom)
{
    [JsonIgnore] internal Func<Adventure,bool> Permits { get; private set; } = null!;
    internal void Bind(string scene,Chapter chapter)
    {
        bool timing = (scene,When.Split('|')) switch
        {
            ("dream", ["inn_rest"]) => true,
            ("elena", ["zone_enter",string zone]) => chapter.World.Regions.Any(r => r.Key == zone),
            ("elena", ["zone_enter",string zone,"first" or "repeat"]) =>
                chapter.World.Regions.Any(r => r.Key == zone),
            ("blade", ["item_purchased",string item]) => chapter.World.Weapons.Any(w => w.Id == item),
            _ => false
        };
        if (!timing) throw new InvalidDataException($"Invalid triggerType {When} in {scene}.");
        Permits=Predicate(Condition,scene,chapter,scene=="elena" && !Custom);
    }

    internal static Func<Adventure,bool> Predicate(string condition,string scene,Chapter chapter,bool useElenaChance,bool allowRandom=true)
    {
        var parts = condition.Length == 0 ? [] : condition.Split('|');
        InvalidDataException Invalid() => new($"Invalid triggerCondition in {scene}: {condition}.");
        if (parts.Length % 2 != 0 || parts.Length > 64) throw Invalid();
        var gates = new List<Func<Adventure,bool>>();
        for (int i=0; i<parts.Length; i+=2)
        {
            string arg=parts[i+1];
            switch (parts[i])
            {
                case "flag" or "not_flag" when chapter.Conditions.ContainsKey(arg):
                    bool required=parts[i]=="flag";
                    gates.Add(game=>game.Flag(arg)==required);
                    break;
                case "level_at_least" or "level_below" when int.TryParse(arg,NumberStyles.None,CultureInfo.InvariantCulture,out int level)
                    && level is >=1 and <=9999:
                    bool minimum=parts[i]=="level_at_least";
                    gates.Add(game=>(game.S.Level>=level)==minimum);
                    break;
                case "random" when allowRandom && double.TryParse(arg,NumberStyles.Float,CultureInfo.InvariantCulture,out double chance)
                    && chance is >= 0 and <= 1:
                    if (useElenaChance) chance=chapter.ElenaChance;
                    gates.Add(game=>game.ScenarioRoll(chance));
                    break;
                default: throw Invalid();
            }
        }
        return game => gates.All(test=>test(game));
    }
}

public sealed partial class Adventure
{
    internal bool ScenarioRoll(double chance) => Roll() < chance;

    private bool ShouldTrigger(string scene, string when)
    {
        var gate=Data.Extra.Scenarios[scene];
        return gate.When==when && !Known(scene) && gate.Permits(this);
    }

    private void MeetElena(string zone, bool first)
    {
        if (MetElena) return;
        var setup=Data.Extra;
        bool meet;
        if (setup.ElenaAlways == 1) meet=true;
        else if (setup.Visits.Count>0)
            meet=setup.Visits.TryGetValue(zone,out var chance) && (chance==-1 || ScenarioRoll(chance));
        else
        {
            var scene=setup.Scenarios["elena"];
            string place="zone_enter|"+zone;
            bool matches=scene.When==place || scene.When==place+(first ? "|first" : "|repeat");
            meet=matches && scene.Permits(this) || !scene.Custom && zone is "cavern" or "peak";
        }
        if (meet) Schedule(zone=="cavern" && !setup.Scenarios["elena"].Custom ? "cave_elena" : "elena");
    }
}
