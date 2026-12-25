using DragonRidge;
using System.Text.Json.Nodes;

static class NativeArtCases
{
    public static void Verify(string path,Action<bool,string> check)
    {
        var m=new TestMod(path+".native-arts");
        m.Use("SkillConfig","SkillEffects","SkillCinematicConfig","EnemyPoolConfig","EnemyTemplateConfig");
        m.Table("EnemyPoolConfig","""
            {"woods":{"formations":[{"formationId":"sample","front":["shadow_slime"],"back":[],"weight":1}]}}
            """);
        m.Table("EnemyTemplateConfig","""{"shadow_slime":{"hp":2000,"atk":1,"def":3}}""");
        var tables=JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Bindings.json")))!["Tables"]!;
        var skills=new JsonObject();
        var effects=new JsonObject();
        var types=new HashSet<string>();
        foreach (var (key,row) in tables["SkillConfig"]!.AsObject())
        {
            var source=row!["Source"]!.DeepClone().AsObject();
            string id="new_"+key;
            source["key"]=id;
            foreach (string field in new[]{"upgradeKey","replaces"})
                if (source.ContainsKey(field)) source[field]="new_"+(string)source[field]!;
            if (source["effectKey"] is { } keyNode)
            {
                string name=keyNode.GetValue<string>();
                var effect=tables["SkillEffects"]![name]!["Source"]!.DeepClone();
                types.Add((string)effect["type"]!);
                effect["effectKey"]="copy_"+name;
                effects.Add("copy_"+name,effect);
                source["effectKey"]="copy_"+name;
            }
            skills.Add(id,source);
        }
        m.Table("SkillConfig",skills.ToJsonString());
        m.Table("SkillEffects",effects.ToJsonString());
        const string cinema="""
            {"new_skill_power_strike":{"file":"skill_last_stand.mp4","flash":"rgba(24,120,205,0.25)",
                "shake":"3","flashDuration":"425","freeze":90,"muted":true},
             "skill_power_strike":{"file":"skill_dragon_awakening.mp4"}}
            """;
        m.Table("SkillCinematicConfig",cinema);
        var pack=m.Load();
        var data=pack.Chapter;
        check(pack.Movies["new_skill_power_strike"] is {Muted:true,Extra:{Color:"1878cd",Flash:425,Shake:3,Freeze:90}}
            && pack.Movies["skill_power_strike"].Extra is {Flash:0} && pack.Movies.Count==5,"new skill movie and extra native movie");
        check(data.Extra.SkillCues["copy_skill_effect_last_stand"].Sound=="sfx_skill_last_stand",
            "original sfx_boss cue belongs to Last Stand");
        check(data.Extra.Arts.Count==19 && data.Extra.Programs.Count==13 && types.Count==9,
            "activate copies of all 19 SkillConfig rows and 9 effect types");
        foreach (var (id,art) in data.Extra.Arts)
        {
            var a=Adventure.Begin(data,1499);
            a.ReadPage(true);
            a.S.Level=art.Level;
            a.S.Health=a.MaxHealth;
            a.Depart();
            a.ReadPage(true);
            if (art.Category=="passive")
            {
                check(a.ArtState(art)=="被动生效","learned "+id);
                if (art.Effect=="combatShield") check(a.Team.Shield==a.ShieldCapacity && a.Team.Shield>0,"passive shield at battle start");
                continue;
            }
            check(a.ModArts.Contains(art) && a.S.Stage==Stage.Battle,"available at rank "+id);
            a.Battle.Energy=a.Rules.EnergyMax;
            string kind=(string)effects[art.Effect]!["type"]!;
            if (kind=="conditional_damage")
            {
                check(a.ArtState(art)=="生命过高","enforce counter threshold for "+id);
                a.S.Health=a.MaxHealth/4;
            }
            if (kind=="buff_with_heal") a.S.Health=a.MaxHealth/2;
            if (kind=="vital_strike") a.Battle.Health=100;
            a.Save(path);
            var copy=Adventure.Load(data,path);
            var turn=a.Cast(id);
            check(turn==copy.Cast(id) && turn.EnergyAfterMove==a.Rules.EnergyMax-art.Cost,"deterministic native effect "+id);
            a.Save(path);
            a=Adventure.Load(data,path);
            check(kind switch
            {
                "damage" or "conditional_damage" or "legend_strike"=>turn.Damage>0,
                "armor_break"=>a.EnemyDefense<3,
                "damage_with_debuff"=>a.Effects.Wounds.Marks["bleed"].Left>=2,
                "vital_strike"=>turn.Damage>=a.Attack*4-3,
                "buff_with_heal"=>turn.Heal>0 && a.AttackNow>a.Attack,
                "dragon_awakening"=>a.Effects.Arts.Buffs.Keys.Order().SequenceEqual(["atk","def","haste"]),
                "rally"=>a.Effects.Arts.Buffs["rally"].Left==3,
                _=>throw new Exception("Unverified native effect "+kind)
            },"effect after save "+kind);
        }
        void Invalid(string before,string after,string reason)
        {
            m.Table("SkillCinematicConfig",cinema.Replace(before,after));
            m.Reject(reason,check);
        }
        Invalid("new_skill_power_strike","missing","playable");
        Invalid("new_skill_power_strike","new_passive_bloodlust","playable");
        Invalid("skill_last_stand.mp4","lost.ogv","Missing assets/skillvfx");
        Invalid("24,120,205","256,120,205","rgba");
        Invalid("\"shake\":\"3\"","\"shake\":14","shake");
        Invalid("\"flashDuration\":\"425\",","","flashDuration");
        Invalid("\"muted\":true","\"muted\":1","boolean");
        Invalid("\"freeze\":90","\"script\":true","script");
        Console.WriteLine("PASS native 19 skills, 9 effect types, rank swaps, combat persistence and cinematic validation");
    }
}
