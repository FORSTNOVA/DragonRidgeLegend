using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DragonRidge;

public sealed record TimedArt(double Value,int Left);

public sealed class ArtTimers
{
    public Dictionary<string,int> Cooldown { get; set; }=[];
    public HashSet<string> Spent { get; set; }=[];
    public Dictionary<string,TimedArt> Buffs { get; set; }=[];
    internal bool Used=>Cooldown.Count+Spent.Count+Buffs.Count>0;
}

public sealed class Wounds
{
    public Dictionary<string,TimedArt> Marks { get; set; }=[];
    internal double Reduce(double defense)=>Marks.TryGetValue("shatter",out var mark)
        ? Math.Floor(defense*(1-mark.Value)) : defense;
}

public sealed partial class Adventure
{
    private bool Learned(ModArt art)=>P.Story.Learned.Contains(art.Key) ||
        !art.StoryOnly && S.Level>=art.Level && (art.Category!="upgrade" || Learned(Art(art.Replaces)));
    private bool Unlocked(ModArt art)=>Learned(art) && art.Available(this);
    private ModArt CurrentArt(ModArt art)=>Data.Upgrades.TryGetValue(art.Key,out var higher) && Unlocked(higher) ? higher : art;
    public ModArt[] ModArts=>Data.Extra.Arts.Values.Where(a=>a.Category!="upgrade")
        .Select(CurrentArt).ToArray();
    public ModArt Art(string id)=>Data.Extra.Arts[id];
    private static string Family(ModArt art)=>art.Category=="upgrade" ? art.Replaces : art.Key;
    public string ArtState(ModArt art)
    {
        if (!Learned(art)) return art.StoryOnly ? "剧情传授" : $"{art.Level} 级解锁";
        if (!art.Available(this)) return "条件未满足";
        if (art.Category=="passive") return "被动生效";
        if (S.Stage!=Stage.Battle) return "仅限战斗";
        if (Dragon.Afraid) return "恐惧中";
        if (Effects.Stun>0) return "眩晕中";
        string family=Family(art);
        if (Effects.Arts.Spent.Contains(family)) return "已施放";
        if (Effects.Arts.Cooldown.TryGetValue(family,out int turns)) return $"冷却 {turns}";
        var plan=Data.Extra.Programs[art.Key];
        if (plan.Below>0 && S.Health>=MaxHealth*plan.Below) return "生命过高";
        return Battle.Energy<art.Cost ? "能量不足" : "";
    }

    public Exchange Cast(string id,bool rear=false,int guard=0)
    {
        if (!Data.Extra.Arts.TryGetValue(id,out var art) || CurrentArt(Art(Family(art)))!=art || ArtState(art)!="")
            throw new InvalidOperationException($"Unavailable skill: {id}.");
        if (rear && !CanAimRear(Move.Custom,id)) throw new InvalidOperationException("The rear target is out of reach.");
        return Resolve(Move.Custom,id,rear,guard);
    }

    private void Pay(ModArt art)
    {
        Battle.Energy-=art.Cost;
        string family=Family(art);
        if (art.Once) Effects.Arts.Spent.Add(family);
        if (art.Cooldown>0) Effects.Arts.Cooldown.Add(family,art.Cooldown);
    }

    private double Buff(string key)=>Effects.Arts.Buffs.TryGetValue(key,out var buff) ? buff.Value : 0;
    private double RallyPower(double scale)
    {
        if (Effects.Arts.Buffs.TryGetValue("rally",out var rally))
        {
            scale*=rally.Value;
            Spend(Effects.Arts.Buffs,"rally",rally);
        }
        return scale;
    }
    private static void Spend(Dictionary<string,TimedArt> effects,string key,TimedArt buff)
    {
        if (buff.Left==1) effects.Remove(key);
        else effects[key]=buff with {Left=buff.Left-1};
    }

    private void TickBuffs()
    {
        var buffs=Effects.Arts.Buffs;
        foreach (var key in buffs.Keys.ToArray())
            if (key!="rally") Spend(buffs,key,buffs[key]);
    }

    private int HurtOverTime(Wounds status,Monster enemy,TurnEvents events,ref string log)
    {
        int damage=0;
        foreach (var kind in status.Marks.Keys.ToArray())
        {
            var mark=status.Marks[kind];
            if (kind!="shatter")
            {
                double ratio=mark.Value==0 ? kind=="poison" ? Data.Extra.EnemyPoison : Rules.EnemyBleedDmgPercent : mark.Value;
                int tick=Math.Max(1,(int)(enemy.Hp*ratio));
                damage+=tick;
                events.BleedTick=true;
                log+=$"，{StatusName(kind)} {tick}";
            }
            Spend(status.Marks,kind,mark);
        }
        return damage;
    }

    private static string StatusName(string op)=>op switch
    {
        "atk"=>"攻击提升", "def"=>"防御提升", "haste"=>"冷却加速", "rally"=>"鼓舞",
        "bleed"=>"流血", "poison"=>"中毒", "burn"=>"灼烧", "shatter"=>"破甲",
        _=>throw new InvalidDataException($"Unknown status {op}.")
    };

    public string ArtStatus=>string.Join("  ·  ",Effects.Arts.Buffs.Concat(Effects.Wounds.Marks)
        .Select(pair=>$"{StatusName(pair.Key)} {pair.Value.Left}"));

    private void ValidateArts(string file)
    {
        var state=Effects.Arts;
        var error=new InvalidDataException($"Invalid custom skill state in {file}.");
        var arts=Data.Extra.Arts;
        if (Effects.ShownClips.Any(id=>id==null ||
            !Data.Extra.Targets.ContainsKey(id) && (!arts.TryGetValue(id,out var skill) || skill.Category=="passive")))
            throw error;
        bool KnownFamily(string id)=>id!=null && arts.TryGetValue(id,out var art) && art.Category is "active" or "ultimate";
        bool ValidRank(string id,Func<ModArt,bool> test)=>KnownFamily(id) &&
            (test(arts[id]) || Data.Upgrades.TryGetValue(id,out var rank) && test(rank));
        foreach (var (id,n) in state.Cooldown)
            if (!ValidRank(id,a=>Learned(a) && n>=1 && n<=a.Cooldown)) throw error;
        foreach (var id in state.Spent)
            if (!ValidRank(id,a=>Learned(a) && a.Once)) throw error;
        void Check(Dictionary<string,TimedArt> list,bool enemy)
        {
            foreach (var (key,mark) in list)
                if (mark==null || mark.Left<=0 || !Data.Extra.Programs.Values.Any(p=>p.Steps.Any(s=>
                    s.Op==key && s.Enemy==enemy && s.Op is ("atk" or "def" or "haste" or "rally" or "bleed" or "poison" or "burn" or "shatter")
                    && s.Value==mark.Value && mark.Left<=s.Count))) throw error;
        }
        if (S.Stage!=Stage.Battle && (state.Used || Effects.Wounds.Marks.Count>0 || Effects.Reserve.Marks.Count>0) ||
            Effects.Reserve.Marks.Count>0 && (!HasRear || InFormation || Escorted)) throw error;
        Check(state.Buffs,false);
        Check(Effects.Wounds.Marks,true);
        Check(Effects.Reserve.Marks,true);
        if (Effects.Line is { } line)
            foreach (var unit in line.Others) Check(unit.Wounds.Marks,true);
        foreach (var guard in Dragon.Guards) Check(guard.Wounds.Marks,true);
    }
}
