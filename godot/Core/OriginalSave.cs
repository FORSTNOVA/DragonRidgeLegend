using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace DragonRidge;

// No original paths, personal names or web markup are stored in the native save.
public record OriginalRecord(int Minutes, int Kills, string[] Awards, string[] Meetings)
{
    // Original LevelSystem keeps awarding experience past the last story rank.
    public const int LevelLimit = 9999;
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SavedObjective? Task { get; init; }
}
public record Transfer(Adventure Game, string Source, string[] Notes);

public static class OriginalSave
{
    public static Transfer Open(Chapter chapter, string file)
    {
        if (chapter.CustomMain)
            throw new InvalidDataException("原版进度需要在原主线中导入。");
        string path = Path.GetFullPath(file);
        var record = ExtensionFiles.ObjectFile(path);
        if (record.ContainsKey("data"))
        {
            if (record.ContainsKey("hero")) throw new InvalidDataException("存档包含两份角色数据。");
            var data = Object(record, "data");
            string format = record.ContainsKey("slot") ? "IndexedDB" : "localStorage";
            var awards = record.ContainsKey("achievements") ? Object(record,"achievements") : null;
            return new Reader(chapter,data).Convert(format,awards);
        }

        // Electron keeps account achievements next to Saves, outside the slots.
        JsonObject? global = null;
        var slot = Directory.GetParent(path)!;
        if (slot.Parent is { Name:"Saves", Parent: { } profile } &&
            (slot.Name == "AutoSave" || slot.Name.StartsWith("Slot_",StringComparison.Ordinal)))
        {
            var awards = Path.Combine(profile.FullName,"Global","achievements.json");
            if (File.Exists(awards))
                global = ExtensionFiles.ObjectFile(ExtensionFiles.Child(profile.FullName,"Global/achievements.json"));
        }
        return new Reader(chapter,record).Convert("Electron",global);
    }

    private static InvalidDataException Invalid(JsonNode owner, string key) =>
        new($"原版存档字段缺失或无效 {owner.GetPath()}.{key}");

    private static JsonObject Object(JsonObject obj,string name) =>
        obj[name] as JsonObject ?? throw Invalid(obj,name);
    private static JsonArray ArrayField(JsonObject obj,string name) =>
        obj[name] as JsonArray ?? throw Invalid(obj,name);
    private static string Text(JsonNode? node,string field) =>
        node is JsonValue value && value.TryGetValue<string>(out string? text) && !string.IsNullOrWhiteSpace(text)
            ? text : throw new InvalidDataException($"原版存档文字无效 {field}");
    private static int Number(JsonObject obj,string name,int min,int max) =>
        obj[name] is JsonValue item && item.TryGetValue<int>(out int n) && n >= min && n <= max
            ? n : throw Invalid(obj,name);
    private static double Stat(JsonObject obj,string name) =>
        obj[name] is JsonValue item && item.TryGetValue<double>(out double n) && n is >= 5 and <= 100
            ? n : throw Invalid(obj,name);
    private static bool Truth(JsonObject obj,string name) =>
        obj[name] is JsonValue item && item.TryGetValue<bool>(out bool b) ? b : throw Invalid(obj,name);

    private sealed class Reader
    {
        private static readonly Regex Tags = new("</?[a-zA-Z][^>]*>",RegexOptions.NonBacktracking);
        private readonly Chapter data;
        private readonly Adventure game;
        private readonly JsonObject root,hero,flags,week;
        private readonly List<string> notes = [];
        private Journey S => game.S;
        private Trail P => game.P;
        private Legacy L => game.L;
        private GuildState G => game.G;

        public Reader(Chapter chapter, JsonObject payload)
        {
            data = chapter;
            root = payload;
            hero = Object(root,"hero");
            flags = Object(root,"storyState");
            week = Object(root,"scheduleState");
            // Stable for the same progress copied between slots or exported from the web.
            // The original has no run ID or saved PRNG. Exclude wall time and display logs.
            var identity = new JsonObject();
            foreach (string key in new[]{"hero","storyState","scheduleState","npcRelations","party","totalKills","currentTown"})
                identity.Add(key,(root[key] ?? throw Invalid(root,key)).DeepClone());
            var digest = SHA256.HashData(Encoding.UTF8.GetBytes(identity.ToJsonString()));
            uint seed = BinaryPrimitives.ReadUInt32LittleEndian(digest);
            game = Adventure.Begin(data,seed,true,new Guid(digest.AsSpan(0,16)));
            S.Stage = Stage.Village;
        }

        public Transfer Convert(string format,JsonObject? achievements)
        {
            Hero();
            Schedule();
            Relationships();
            Story();
            Archives(achievements);
            int maxHp = Number(hero,"maxHp",1,10000000);
            int hp = Number(hero,"hp",1,maxHp);
            int capacity = game.MaxHealth;
            if (capacity != maxHp)
                notes.Add($"生命上限按当前装备和队伍重算为 {capacity}。");
            S.Health = Math.Min(capacity,hp);
            if (hp > capacity) notes.Add($"当前生命从 {hp} 调整至上限。");
            S.Message = $"原版进度已导入。{game.Guide}";
            notes.Insert(0,S.Stage switch {
                Stage.Opening => "序章尚未完成，从开场剧情继续。",
                Stage.Finale => "接续已选择的结局，可开启新周目。",
                Stage.Choice => "魔龙已击败，请完成最终抉择。",
                _ => "按原版区域倍率，从当前城镇继续。"
            });
            notes.Add("原版未保存完整敌方战局，不接续战斗。");
            notes.Add("原版技能和被动依等级重算，清除临时状态和冷却。");
            if (P.Story.Learned.Count>0) notes.Add($"已保留 {P.Story.Learned.Count} 项模组战技和被动。");
            notes.Add("出战场次从导入后统计，保留原版累计击杀。");
            notes.Add("任务进度按剧情标记重算，随机数按导入进度生成。");
            game.ValidateState("原版存档");
            return new(game,format,notes.ToArray());
        }

        // Story-taught skills and early unlocks cannot be inferred from level.
        private void LearnedSkills(string field,bool passive)
        {
            var seen=new HashSet<string>();
            foreach (var item in ArrayField(hero,field))
            {
                string id=Text(item,"hero."+field);
                if (!seen.Add(id)) throw new InvalidDataException($"原版存档战技重复 {id}");
                bool stock=passive ? id is "passive_shield_block" or "passive_battle_instinct" or
                    "passive_bloodlust" or "passive_dragon_heritage" or "passive_fatal_chain" or "passive_indomitable_will"
                    : data.Extra.Targets.ContainsKey(id);
                if (!stock)
                {
                    if (!data.Extra.Arts.TryGetValue(id,out var art) || (art.Category=="passive")!=passive)
                        throw new InvalidDataException($"请检查模组与战技分类 hero.{field} / {id}");
                    P.Story.Learned.Add(id);
                }
            }
        }

        private void Hero()
        {
            S.Level = Number(hero,"level",1,OriginalRecord.LevelLimit);
            if (S.Level>data.Levels.Length) notes.Add("超过剧情等级，按原版后续成长数值续玩。");
            S.Experience = Number(hero,"xp",0,game.Rank.Experience-1);
            S.Gold = Number(hero,"gold",0,99999999);
            S.Potions = Number(hero,"potions",0,data.PotionLimit);
            G.Blessings = Number(hero,"blessingStacks",0,99);
            var stats = Object(hero,"stats");
            S.Strength = Stat(stats,"STR");
            S.Constitution = Stat(stats,"CON");
            G.Agility = Stat(stats,"AGI");
            G.Intellect = Stat(stats,"INT");
            G.Will = Stat(stats,"WIL");
            G.Charm = Stat(stats,"CHA");
            G.HeroBack = Text(hero["row"],"hero.row") switch {
                "front" => false,"back" => true,_ => throw Invalid(hero,"row")
            };
            G.Boosts = Number(hero,"_boostTrainUsed",0,3);
            G.ResetUsed = Truth(hero,"_respecUsed");
            foreach (var talent in ArrayField(hero,"talents"))
            {
                var key = Text(talent,"hero.talents");
                if (!G.Talents.Add(key) || !game.Tree.Any(t => t.Key==key))
                    throw new InvalidDataException($"未知或重复的天赋 {key}");
            }

            LearnedSkills("skills",false);
            LearnedSkills("passives",true);
            int weapon = Gear("weaponKey",game.Map.Weapons);
            P.Armor = Gear("armorKey",game.Map.Armor);
            bool blade = weapon == game.Map.Weapons.Length;
            G.Weapon = blade ? 0 : weapon;
            P.HasBlade = blade || Flag("obtained_hero_blade") || Flag("blade_awakened") || Flag("dragon_contract");
            L.LostBlade = P.HasBlade && !blade;
            if (L.LostBlade) notes.Add("曾取得英雄之刃，保留当前武器，可在店内补买。");
            if (P.HasBlade) Mark("blade");
        }

        private int Gear(string field, Equipment[] catalog)
        {
            if (!hero.TryGetPropertyValue(field,out var node)) throw Invalid(hero,field);
            if (node == null) return 0; // Explicit unequipped state from packHeroData.
            string id = Text(node,"hero."+field);
            for (int i=0;i<catalog.Length;i++)
                if (catalog[i].Key==id || catalog[i].Id==id || catalog[i].Name==id) return i+1;
            throw new InvalidDataException($"无法识别装备 {field} / {id}");
        }

        private void Schedule()
        {
            S.Week = Number(week,"totalWeeks",1,int.MaxValue-50)-1;
            if (Number(week,"month",1,12)!=game.Month || Number(week,"year",1,int.MaxValue)!=game.Year ||
                Number(week,"week",1,4)!=S.Week%4+1) throw Invalid(week,"totalWeeks");
            S.Mood = Number(week,"mood",0,100);
            S.Fatigue = Number(week,"fatigue",0,100);
            S.Actions = Number(week,"actionPoints",0,12);
            // The original persists unspent AP, not the start-of-week budget.
            S.Budget = Math.Max(S.Actions,S.Week == 0 ? 10 : Math.Max(3,10+(S.Mood>=80?2:S.Mood<50?-2:0)-S.Fatigue/30));
            G.Patience = Number(week,"patiencePoints",0,3);
            G.Darkness = Number(week,"darkValue",0,150);
            G.TrainedThisWeek = Number(hero,"_boostTrainWeek",0,game.WeekNumber) == game.WeekNumber;
            var scores = Object(week,"courseScores");
            if (scores.ContainsKey("combat")) G.CombatScore = Number(scores,"combat",0,10000000);
            if (scores.ContainsKey("magic")) G.MagicScore = Number(scores,"magic",0,10000000);
            foreach (var plan in data.Extra.Plans.Where(p => p.Score > 0 && scores.ContainsKey(p.Course)))
                G.Scores[plan.Course] = Number(scores,plan.Course,0,10000000);
            foreach (var (when,entry) in Object(week,"examResults"))
            {
                if (entry is not JsonObject exam) throw Invalid(week,"examResults");
                string grade = Text(exam["grade"],"examResults.grade");
                if (!game.Exams.Any(e=>e.Grade==grade && e.Week.ToString(CultureInfo.InvariantCulture)==when && e.Week<=game.WeekNumber))
                    throw Invalid(exam,"grade");
                if (Truth(exam,"passed")) G.Passed.Add(grade);
            }
        }

        // Flags in the original are sparse, especially after newGamePlus.
        private bool Flag(string name) => flags.ContainsKey(name) && Truth(flags,name);
        private void Mark(string scene)
        {
            if (!game.Known(scene)) P.Read.Add(scene);
        }

        private void Relationships()
        {
            foreach (var entry in ArrayField(root,"battleLog"))
            {
                if (entry is not JsonObject log) throw Invalid(root,"battleLog");
                string message = Text(log["msg"],"battleLog.msg");
                if (message.Length>600 || L.Events.Count==60) throw Invalid(root,"battleLog");
                var plain = System.Net.WebUtility.HtmlDecode(Tags.Replace(message,"")).Trim();
                if (plain.Length == 0) throw Invalid(log,"msg");
                L.Events.Add(plain);
            }
            foreach (var (npc,value) in Object(root,"npcRelations"))
            {
                string key = Npc(npc);
                if (value is not JsonObject bond) throw Invalid(root,"npcRelations");
                if (key is "netharion" or "zeras" or "mystery_voice")
                {
                    if (Number(bond,"affection",0,200)!=0)
                        notes.Add($"剧情角色 {key} 没有城镇关系栏。");
                    continue;
                }
                if (!G.Bonds.TryGetValue(key,out var target)) throw Invalid(root,"npcRelations."+npc);
                target.Affection = Number(bond,"affection",0,200);
                if (bond["affinity"] is not JsonValue affinity || !affinity.TryGetValue<double>(out var closeness) || closeness is < 0 or > 5)
                    throw Invalid(bond,"affinity");
                target.Closeness = (int)Math.Round(10*closeness,MidpointRounding.AwayFromZero);
                foreach (var unlocked in ArrayField(bond,"unlockedEvents"))
                {
                    string scene = Text(unlocked,"unlockedEvents") switch {
                        "event_first_memory" => "first_", "event_confession" => "trust_",
                        _ => throw Invalid(bond,"unlockedEvents")
                    };
                    Mark(scene+key);
                }
            }
            if (week.ContainsKey("npcInteractWeek"))
            foreach (var (npc,_) in Object(week,"npcInteractWeek"))
            {
                if (!G.Bonds.TryGetValue(Npc(npc),out var target)) throw Invalid(week,"npcInteractWeek."+npc);
                target.Weekly = Number(Object(week,"npcInteractWeek"),npc,0,2);
            }

            // GameCore saves party, but PartySystem also maintains a separate live
            // list. A departure does not clear *_joined. Logs are newest first.
            var explicitMembers = ArrayField(root,"party");
            foreach (var entry in explicitMembers)
            {
                string key = entry is JsonObject item ? Text(item["key"],"party.key") : Text(entry,"party");
                var member = game.Companions.SingleOrDefault(m=>m.Key==key);
                if (member == null || G.Lineup.ContainsKey(key)) throw Invalid(root,"party");
                bool front = member.Front;
                if (entry is JsonObject card && card.ContainsKey("row"))
                    front = Text(card["row"],"party.row") switch {
                        "front" => true,"back" => false,_ => throw Invalid(card,"row")
                    };
                G.Lineup.Add(key,front);
            }
            if (explicitMembers.Count==0)
            {
                foreach (var member in game.Companions)
                {
                    string joined = member.Name+"加入了队伍";
                    string left = member.Name+"离开了队伍";
                    var latest = L.Events.FirstOrDefault(t => t.Contains(joined) || t.Contains(left));
                    if (latest != null ? latest.Contains(joined) : Flag(member.Key+"_joined"))
                        G.Lineup.Add(member.Key,member.Front);
                }
                notes.Add(G.Lineup.Count>0 ? "队伍栏为空，成员依据招募标记与最近日志推定。" : "原档没有可确认的在队成员，可在营地邀请。");
            }
            int frontSlots = G.HeroBack ? 2 : 1;
            foreach (var key in G.Lineup.Keys.ToArray())
            {
                Mark("invite_"+key);
                if (!G.Lineup[key]) continue;
                if (frontSlots>0) frontSlots--;
                else
                {
                    G.Lineup[key]=false;
                    notes.Add($"{game.Member(key).Name} 调整至后排，前排最多两人。");
                }
            }
            if (G.HeroBack && !G.Lineup.Values.Contains(true))
            {
                G.HeroBack=false;
                notes.Add("原阵型没有前排，主角调整至前排。");
            }
        }

        private static string Npc(string raw) => raw.StartsWith("npc_",StringComparison.Ordinal) ? raw[4..] : raw;

        private void Choice(string key,int value)
        {
            Mark(key);
            L.Choices.Add(key,value);
        }

        private void Story()
        {
            P.Story.Flags.UnionWith(data.ScriptFlags.Where(Flag));
            string town = Text(root["currentTown"],"currentTown");
            P.Town = Array.FindIndex(game.Map.Towns,t=>t.Key==town);
            if (P.Town<0) throw Invalid(root,"currentTown");
            foreach (var t in game.Map.Towns.Skip(1))
            {
                string flag=t.Key switch {
                    "boulder"=>"boulder_town_unlocked", "luminara"=>"luminara_city_unlocked", "capital"=>"capital_unlocked",
                    _=>t.Key+"_unlocked"
                };
                if (town==t.Key || Flag(flag)) Mark("travel_"+t.Key);
            }
            foreach (var area in game.Map.Regions)
                if (Flag(area.Key+"_entered")) Enter(area.Key);

            if (flags.ContainsKey("_zoneClearedEnemies"))
                foreach (var (zone,list) in Object(flags,"_zoneClearedEnemies"))
                    RecordKills(zone,list);
            foreach (var (key,zone) in new[]{("forest_cleared","woods"),("cavern_cleared","cavern")})
            {
                if (flags[key] is JsonArray list) RecordKills(zone,list);
                else if (Flag(key))
                {
                    Enter(zone);
                    var area = game.Zone(zone);
                    foreach (int index in area.Roster()) game.RecordVictory(area,index);
                }
            }
            foreach (var (key,enemy) in new[]{
                ("defeated_zeras","dark_mage"), ("defeated_mordred","shadow_knight"),
                ("defeated_shadow_whelp","shadow_whelp"), ("defeated_wild_guardian","wild_guardian"),
                ("defeated_ancient_dragon_golem","ancient_dragon_golem"), ("defeated_void_voice","void_voice"),
                ("shadow_memory_witnessed","memory_of_selvator")})
                if (Flag(key)) Beat(enemy);

            if (game.Cleared(game.Zone("woods"))) Mark("forest_clear");
            if (game.Defeated("dark_mage")) Mark("zeras");
            if (game.Defeated("shadow_knight")) Mark("mordred_win");
            foreach (var (key,scene) in new[]{
                ("met_elena","elena"), ("met_mordred","mordred_intro"), ("lilian_herb_quest","first_lilian"),
                ("elsa_blessing","first_elsa"), ("cecilia_song_heard","first_cecilia"),
                ("dream_of_dragon","dream_dragon"), ("dream_of_goddess","dream_goddess"),
                ("goddess_tear_obtained","tear"), ("blade_awakened","awaken_blade"),
                ("allen_sacrificed","level_19"), ("edmond_sacrificed","level_14")})
                if (Flag(key)) Mark(scene);
            if (Flag("dragon_contract"))
            {
                L.Contract = true;
                Enter("luminara_ruins");
                Mark("contract");
            }
            if (flags.ContainsKey("ancient_text_read"))
            {
                int fragments=Number(flags,"ancient_text_read",0,999999);
                L.Fragments=Math.Min(5,fragments);
                if (fragments>=5) Mark("inscriptions");
            }
            if (flags.ContainsKey("dragon_scale_collected") && Number(flags,"dragon_scale_collected",0,999999)>0)
                Mark("scale");
            if (Flag("shadow_council_exposed")) Enter("capital_underground");
            if (Flag("focus_sword") && Flag("focus_scholar") || Flag("saved_village") && Flag("pursued_dragon"))
                throw Invalid(root,"storyState.choice");
            if (Flag("focus_sword")) Choice("way_vow",0);
            else if (Flag("focus_scholar")) Choice("way_vow",1);
            if (Flag("trusted_mordred")) Choice("way_warning",0);
            if (Flag("saved_village")) Choice("way_village",0);
            else if (Flag("pursued_dragon")) Choice("way_village",1);
            if (Flag("corruption_1")) Choice("way_first",1);
            if (Flag("corruption_2")) Choice("way_second",1);
            if (Flag("corruption_final")) Choice("way_final",1);
            if (Flag("game_completed") || Flag("dragon_defeated") || Flag("boss_defeated"))
            {
                Beat("netharion");
                Mark("dragon_win");
                var choices = new[]{"final_purify","final_destroy","final_absorb"}.Where(Flag).ToArray();
                if (choices.Length>1) throw Invalid(root,"storyState.final");
                if (choices.Length==0) S.Stage=Stage.Choice;
                else
                {
                    P.Ending = game.FateFor(choices[0] switch {
                        "final_purify"=>"purification","final_destroy"=>"sacrifice","final_absorb"=>"corruption",
                        _ => throw Invalid(root,"storyState.final")
                    }).Key;
                    P.Endings.Add(P.Ending);
                    Mark("end_"+P.Ending);
                    S.Stage=Stage.Finale;
                }
            }
            L.Kills=Number(root,"totalKills",0,100000000);
            if (!Flag("intro_shown") && S.Level==1 && P.Entered.Count==0 && L.Kills==0 && P.Town==0)
                S.Stage=Stage.Opening;
        }

        private void Enter(string area)
        {
            P.Entered.Add(area);
            if (area!="woods") Mark("visit_"+area);
        }

        private void Beat(string key)
        {
            int id=Array.FindIndex(data.Foes,f=>f.Key==key);
            var regions=game.Map.Regions.Where(z=>z.Roster().Contains(id)).ToArray();
            if (regions.Length != 1)
                throw new InvalidDataException($"当前模组无法唯一定位剧情敌人 {key}。");
            Enter(regions[0].Key);
            game.RecordVictory(regions[0],id);
            if (game.Map.Scenes.ContainsKey("victory_"+key)) Mark("victory_"+key);
        }

        private void RecordKills(string zone,JsonNode? values)
        {
            var area = game.Map.Regions.SingleOrDefault(r=>r.Key==zone);
            if (area==null || values is not JsonArray list) throw Invalid(flags,zone);
            var roster = area.Roster();
            foreach (var entry in list)
            {
                var name = Text(entry,zone);
                var candidates = roster.Where(i=>data.Foes[i].Name==name || data.Foes[i].Key==name).ToArray();
                if (candidates.Length!=1) throw new InvalidDataException($"区域 {zone} 无法唯一匹配战绩 {name}");
                Enter(zone);
                game.RecordVictory(area,candidates[0]);
            }
        }

        private void Archives(JsonObject? account)
        {
            var earned = new List<string>();
            if (account!=null)
            {
                foreach (var (id,value) in account)
                {
                    var award = data.Awards.SingleOrDefault(a=>a.Id==id);
                    if (award==null || value is not JsonObject row) throw Invalid(account,id);
                    if (Truth(row,"earned")) earned.Add(award.Key);
                }
                notes.Add($"读取手动档时合入 {earned.Count} 项原版成就。");
            }
            else notes.Add("未附全局成就，读取后按已知进度判定。");
            SavedObjective? quest = null;
            if (root["currentQuest"] != null)
            {
                var objective = Object(root,"currentQuest");
                string ReadText(string field,int limit)
                {
                    string raw = Text(objective[field],"currentQuest."+field);
                    string plain = System.Net.WebUtility.HtmlDecode(Tags.Replace(raw,"")).Trim();
                    if (plain.Length == 0 || plain.Length > limit || plain.Any(char.IsControl)) throw Invalid(objective,field);
                    return plain;
                }
                quest = new(ReadText("name",18),objective.ContainsKey("desc") ? ReadText("desc",112) : null);
                // Electron persists the resolved name and description, without the quest ID.
                var matches=data.Extra.Requests.Where(q=>data.ScriptQuests.Contains(q.Key) &&
                    q.Name==quest.Name && q.Brief==quest.Brief).ToArray();
                if (matches.Length==1)
                {
                    P.Story.Quest=matches[0].Key;
                    P.Story.AssignedAt=S.Level;
                    notes.Add($"原目标「{quest.Name}」与模组任务完全匹配，接续该剧情指引。");
                }
                else notes.Add($"原目标「{quest.Name}」保存在任务册末页。");
            }
            S.Original = new OriginalRecord(Number(root,"playTime",0,int.MaxValue),L.Kills,earned.ToArray(),
                data.Meetings.Where(Flag).ToArray()) { Task = quest };
        }
    }
}
