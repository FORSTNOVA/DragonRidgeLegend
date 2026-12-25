using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace DragonRidge;

public static partial class Mods
{
    private static bool IsSequence(Entry entry) => entry is {Table:"SkillEffects",Value:JsonObject fields} &&
        JsonNode.DeepEquals(fields["type"],"sequence");

    private static void CompileArts(JsonObject data,Bindings map,Dictionary<string,Entry> entries,Strings strings)
    {
        var options=data["Extra"]!;
        var arts=options["Arts"]!.AsObject();
        var programs=options["Programs"]!.AsObject();
        var effects=map.Tables["SkillEffects"];
        var links=options["Effects"]!.AsObject();
        int maxEnergy=(int)data["Tuning"]!["EnergyMax"]!;
        var upgrades=new Dictionary<string,(string Key,int Level)>();
        var compiled=new Dictionary<string,ArtProgram>();
        foreach (var row in entries.Values.Where(e=>e.Table=="SkillConfig" && !map.Tables[e.Table].ContainsKey(e.Id)))
        {
            string id=row.Id, at=row.Origin;
            var field=row.Value.AsObject();
            if (field.ContainsKey("key") && !JsonNode.DeepEquals(field["key"],id))
                throw new InvalidDataException($"Mismatched skill key in {at}.");
            string Key(string name)=>Identifier(field[name],at+"."+name);
            int Int(string name,int min,int max)=>(int)ConvertNumber(field[name],new Field([],"integer",min,max),at+"."+name);
            string Text(string key,int limit)=>(string)ConvertField(strings.Resolve(Key(key),at),
                new Field([],"text",1,limit),at+"."+key,data)!;
            string name=Text("nameKey",24), desc=Text("descKey",150), category=Key("category");
            int level=Int("unlockLevel",1,(int)options["MaxLevel"]!);
            bool story=field.ContainsKey("learnBy") && Key("learnBy") switch
            {
                "story"=>true, "level"=>false, _=>throw new InvalidDataException($"Expected level or story in {at}.learnBy.")
            };
            string gate=field.ContainsKey("triggerCondition") ? ExtensionFiles.Text(field["triggerCondition"],at) : "";
            string[] common=["key","nameKey","descKey","category","unlockLevel","learnBy","triggerCondition"];
            ModArt art;
            if (category=="passive")
            {
                Section(field,at,[..common,"effect","value"]);
                string kind=Key("effect");
                double amount=kind switch
                {
                    "healOnKill" or "combatShield" or "dodgeBonus"=>Ratio(field,"value",at,1),
                    "defendExtraDef"=>Int("value",1,1000),
                    "deathSave"=>Int("value",1,1),
                    "comboCritBoost"=>Ratio(field,"value",at,10),
                    _=>throw new InvalidDataException($"Unknown passive effect {kind} in {at}.")
                };
                if (amount<=0 || kind=="comboCritBoost" && amount<1) throw new InvalidDataException($"Invalid passive value in {at}.");
                art=new(id,name,desc,category,"self","",level,0,0,false,story,gate,kind,amount);
            }
            else
            {
                bool upgrade=category=="upgrade";
                if (!upgrade && category is not ("active" or "ultimate"))
                    throw new InvalidDataException($"Unknown skill category {category} in {at}.");
                Section(field,at,[..common,"targetTag","effectKey","cooldown","energyCost","oncePerBattle",
                    ..(upgrade ? new[]{"replaces"} : new[]{"upgradeKey","upgradeLevel"})]);
                string target=Key("targetTag"), reference=Key("effectKey");
                if (target is not ("self" or "melee" or "ranged" or "magic" or "pierce" or "aoe"))
                    throw new InvalidDataException($"Unknown targetTag {target} in {at}.");
                int cost=field.ContainsKey("energyCost") ? Int("energyCost",0,maxEnergy) : category switch
                {
                    "ultimate"=>maxEnergy, "upgrade"=>0, _=>(int)data["EnergyCost"]!
                };
                bool once=field.ContainsKey("oncePerBattle")
                    ? (bool)ConvertField(field["oncePerBattle"],new Field([],"boolean",0,0),at,data) : category=="ultimate";
                if (field.ContainsKey("upgradeKey") || field.ContainsKey("upgradeLevel"))
                    upgrades.Add(id,(Key("upgradeKey"),Int("upgradeLevel",1,(int)options["MaxLevel"]!)));
                art=new(id,name,desc,category,target,upgrade ? Key("replaces") : "",level,Int("cooldown",0,99),
                    cost,once,story,gate,reference,0);
                ProgramFor(id,reference,target,at);
            }
            arts.Add(id,JsonSerializer.SerializeToNode(art));
        }
        foreach (var (id,next) in upgrades)
            if (arts[next.Key] is not JsonObject rank || !JsonNode.DeepEquals(rank["Replaces"],id) || (int)rank["Level"]! != next.Level)
                throw new InvalidDataException($"Inconsistent upgradeKey or upgradeLevel for SkillConfig/{id}.");
        foreach (var (skill,link) in links)
        {
            string reference=(string)link!;
            if (entries.TryGetValue("SkillEffects/"+reference,out var row) && IsSequence(row))
                ProgramFor(skill,reference,(string)options["Targets"]![skill]!,row.Origin);
        }
        foreach (var row in entries.Values.Where(IsSequence))
            if (!compiled.ContainsKey(row.Id)) throw new InvalidDataException($"Unreferenced skill effect in {row.Origin}.");

        void ProgramFor(string id,string key,string target,string at)
        {
            if (!compiled.TryGetValue(key,out var plan))
            {
                JsonObject spec;
                if (entries.TryGetValue("SkillEffects/"+key,out var row))
                {
                    at=row.Origin;
                    if (!IsSequence(row) && effects.TryGetValue(key,out var original))
                    {
                        spec=original.Source.DeepClone().AsObject();
                        foreach (var (name,value) in row.Value.AsObject())
                        spec[name]=value is null
                            ? throw new InvalidDataException($"Empty effect field {at}.{name}.")
                            : value.DeepClone();
                    }
                    else spec=row.Value.AsObject();
                }
                else if (effects.TryGetValue(key,out var original)) spec=original.Source.AsObject();
                else throw new InvalidDataException($"Unknown effect {key} in {at}.");
                if (spec.ContainsKey("effectKey") && !JsonNode.DeepEquals(spec["effectKey"],key))
                    throw new InvalidDataException($"Mismatched effectKey {key} in {at}.");
                plan=CompileProgram(spec,at);
                compiled.Add(key,plan);
                if (spec.ContainsKey("vfxKey") || spec.ContainsKey("sfxKey"))
                {
                    var cue=SkillCue.Parse(spec.ContainsKey("sfxKey") ? Identifier(spec["sfxKey"],at) : null,
                        spec.ContainsKey("vfxKey") ? Identifier(spec["vfxKey"],at) : null,at);
                    options["SkillCues"]![key]=JsonSerializer.SerializeToNode(cue);
                }
            }
            programs.Add(id,JsonSerializer.SerializeToNode(plan));
            bool attack=plan.Steps.Any(s=>s.Enemy);
            if (attack==(target=="self"))
                throw new InvalidDataException($"Incompatible targetTag {target} for effect {key} in skill {id}.");
        }
    }

    private static double Ratio(JsonObject row,string name,string at,double max)=>
        (double)ConvertNumber(row[name],new Field([],"number",0,max),at+"."+name);

    private static ArtProgram CompileProgram(JsonObject row,string at)
    {
        string type=Identifier(row["type"],at+".type");
        void Check(params string[] names)=>Section(row,at,["effectKey","type","sfxKey","vfxKey",..names]);
        int Int(string key,int max)=>(int)ConvertNumber(row[key],new Field([],"integer",1,max),at+"."+key);
        double Number(string key,double max=1)=>Ratio(row,key,at,max);
        ArtStep Hit(double power,double pierce=0,StepTest? test=null)
        {
            var (min,max)=Bonus(row,at);
            return new("hit",power,1,min,max,pierce,Amount(row,"critFlags",at,0,1)==1,When:test);
        }
        string[] damage=["damageMultiplier","randomBonusMin","randomBonusMax","critFlags"];
        ArtStep Damage()=>Hit(Number("damageMultiplier",20));
        switch (type)
        {
            case "sequence":
                Check("steps");
                if (row["steps"] is not JsonArray {Count:>=1 and <=16} steps)
                    throw new InvalidDataException($"Expected 1 to 16 skill steps in {at}.");
                var plan=steps.Select((op,i)=>ReadStep(op,$"{at}.steps[{i}]")).ToArray();
                if (plan.Sum(x=>x.Op=="hit" ? x.Count : 0)>24)
                    throw new InvalidDataException($"More than 24 hits per skill in {at}.");
                if (plan.TakeWhile(s=>s.Op!="hit").Any(s=>s.Op=="drain"))
                    throw new InvalidDataException($"Drain must follow damage in {at}.");
                return new(0,plan);
            case "damage":
                Check(damage);
                return new(0,[Damage()]);
            case "conditional_damage":
                Check([..damage,"hpThresholdPercent"]);
                double below=Number("hpThresholdPercent");
                if (below==0) throw new InvalidDataException($"Empty health threshold in {at}.");
                return new(below,[Damage()]);
            case "damage_with_debuff":
                Check([..damage,"debuff","debuffDuration"]);
                string kind=Identifier(row["debuff"],at);
                if (kind is not ("bleed" or "poison" or "burn")) throw new InvalidDataException($"Unknown debuff in {at}.");
                return new(0,[Damage(),new(kind,0,Int("debuffDuration",50))]);
            case "armor_break":
                Check([..damage,"defReducePercent","defReduceDuration"]);
                return new(0,[Damage(),new("shatter",Number("defReducePercent"),Int("defReduceDuration",50))]);
            case "legend_strike":
                Check([..damage,"ignoreDefPercent"]);
                return new(0,[Hit(Number("damageMultiplier",20),Number("ignoreDefPercent"))]);
            case "vital_strike":
                Check([..damage,"executeThreshold","executeMultiplier"]);
                double threshold=Number("executeThreshold");
                return new(0,[Hit(Number("executeMultiplier",20),test:new("target_hp_below",threshold,"")),
                    Hit(Number("damageMultiplier",20),test:new("target_hp_at_least",threshold,""))]);
            case "buff_with_heal":
                Check("buffType","buffMultiplier","buffDuration","healPercent");
                string buff=row.ContainsKey("buffType") ? Identifier(row["buffType"],at) : "atk";
                if (buff is not ("atk" or "def")) throw new InvalidDataException($"Unknown buffType in {at}.");
                return new(0,[new(buff,Number("buffMultiplier",3),Int("buffDuration",50)),new("heal",Number("healPercent"))]);
            case "dragon_awakening":
                Check("atkBuff","defBuff","cdAccel","duration");
                int count=Int("duration",50);
                return new(0,[new("atk",Number("atkBuff",3),count),new("def",Number("defBuff",3),count),
                    new("haste",Int("cdAccel",20),count)]);
            case "rally":
                Check("damageMultiplier","rallyStacks");
                return new(0,[new("rally",Number("damageMultiplier",5),Int("rallyStacks",30))]);
            default: throw new InvalidDataException($"Unknown skill effect type {type} in {at}.");
        }
    }

    private static (int Min,int Max) Bonus(JsonObject row,string at)
    {
        if (!row.ContainsKey("randomBonusMin") && !row.ContainsKey("randomBonusMax")) return (0,0);
        int Read(string name)=>(int)ConvertNumber(row[name],new Field([],"integer",0,5000),at+"."+name);
        int min=Read("randomBonusMin"), max=Read("randomBonusMax");
        if (max<min) throw new InvalidDataException($"Reversed random bonus in {at}.");
        return (min,max);
    }

    private static ArtStep ReadStep(JsonNode? input,string at)
    {
        if (input is not JsonObject row) throw new InvalidDataException($"Expected an operation at {at}.");
        string op=Identifier(row["op"],at+".op");
        string[] fields=op switch
        {
            "hit"=>["multiplier","hits","randomBonusMin","randomBonusMax","ignoreDefPercent","critFlags"],
            "heal" or "shield" or "drain"=>["percent"],
            "bleed" or "poison" or "burn" or "shatter" or "atk" or "def"=>["percent","duration"],
            "haste"=>["amount","duration"], "energy"=>["amount"], "cleanse"=>[],
            "rally"=>["multiplier","stacks"],
            _=>throw new InvalidDataException($"Unknown skill operation {op} at {at}.")
        };
        Section(row,at,["op","when","chance",..fields]);
        int Int(string key,int max)=>(int)ConvertNumber(row[key],new Field([],"integer",1,max),at+"."+key);
        double value=op switch
        {
            "hit" or "rally"=>Ratio(row,"multiplier",at,op=="hit" ? 20 : 5),
            "energy" or "haste"=>Int("amount",op=="haste" ? 20 : 9999),
            "cleanse"=>1,
            _=>Ratio(row,"percent",at,op is "atk" or "def" ? 3 : 1)
        };
        if (value<=0 || op=="rally" && value<1) throw new InvalidDataException($"Invalid {op} amount at {at}.");
        int count=op switch
        {
            "hit"=>Amount(row,"hits",at,1,8,1),
            "rally"=>Int("stacks",30),
            "energy" or "heal" or "shield" or "drain" or "cleanse"=>1,
            _=>Int("duration",50)
        };
        double chance=row.ContainsKey("chance") ? Ratio(row,"chance",at,1) : 1;
        double pierce=row.ContainsKey("ignoreDefPercent") ? Ratio(row,"ignoreDefPercent",at,1) : 0;
        var (min,max)=Bonus(row,at);
        StepTest? test=row.ContainsKey("when") ? ReadTest(ExtensionFiles.Text(row["when"],at),at) : null;
        var step=new ArtStep(op,value,count,min,max,pierce,Amount(row,"critFlags",at,0,1)==1,chance,test);
        if (!step.Enemy && test!=null && test.Kind.StartsWith("target_",StringComparison.Ordinal))
            throw new InvalidDataException($"Target condition on a hero effect in {at}.");
        return step;
    }

    private static StepTest ReadTest(string source,string at)
    {
        var parts=source.Split('|');
        string kind=parts[0];
        switch (parts)
        {
            case ["self_hp_below" or "self_hp_at_least" or "target_hp_below" or "target_hp_at_least",var ratio]
                when double.TryParse(ratio,NumberStyles.Float,CultureInfo.InvariantCulture,out double amount) && amount is >=0 and <=1:
                return new(kind,amount,"");
            case ["energy_at_least" or "combo_at_least" or "round_at_least",var raw]
                when int.TryParse(raw,NumberStyles.None,CultureInfo.InvariantCulture,out int n) && n<=9999:
                return new(kind,n,"");
            case ["target_has","poison" or "burn" or "bleed" or "shatter"]: return new(kind,0,parts[1]);
            case ["flag" or "not_flag",var key]: return new(kind,0,Identifier(key,at));
            case ["target_boss" or "target_front" or "target_back" or "self_poisoned"]: return new(kind,0,"");
            default: throw new InvalidDataException($"Unknown when condition {source} in {at}.");
        }
    }
}
