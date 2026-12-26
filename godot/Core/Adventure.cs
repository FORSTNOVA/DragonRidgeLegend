using System;
using System.IO;
using System.Linq;

namespace DragonRidge;

/// <summary>One independent campaign. A committed command is always a resumable state.</summary>
public sealed partial class Adventure
{
    public Chapter Data { get; }
    public Journey S { get; }
    public Balance Rules => Data.Tuning;
    private int ExtraLevels => Math.Max(0, S.Level - Data.Levels.Length);
    public int LevelLimit => S.Original is null ? Data.Extra.MaxLevel : OriginalRecord.LevelLimit;
    public bool HasTraveled => P.Entered.Count > 0;
    // LevelSystem.checkLevelUp grants 10 HP, 2 ATK and 1 DEF per level beyond LevelCurve.
    public Rank Rank => RankAt(S.Level);
    private Rank RankAt(int level) => level <= Data.Levels.Length ? Data.Levels[level - 1] :
        new Rank("", Data.Hero.BaseXp + (level-1) * Data.Hero.XpStep, Data.Extra.Health, Data.Extra.Attack, Data.Extra.Armor);
    public string Title => L.Honor == "" ? Data.Levels.Take(S.Level).Last(r => r.Title.Length > 0).Title :
        Data.Prizes.Single(p => p.Key == L.Honor).Title;
    private int BaseHealth => Data.Hero.Health + (int)(Stat(2) * 1.5) + 8 * (S.Level - 1)
        + Data.Levels.Take(S.Level).Sum(r => r.Health) + Data.Extra.Health * ExtraLevels + BonusHealth;
    public int MaxHealth => BaseHealth * (Joined("silverwing") ? 125 : 100) / 100;
    private int BaseAttack => Data.Hero.Attack + (int)(Stat(0) * .7) + Data.Levels.Take(S.Level).Sum(r => r.Attack) + Data.Extra.Attack * ExtraLevels
        + WeaponBonus + BonusAttack;
    private int ArmedAttack => BaseAttack * (Joined("adrian") ? 110 : 100) / 100;
    private int Bless(int attack) => G.Blessings > 0 ? (int)(attack * 1.1) : attack;
    public int Attack => Bless(ArmedAttack);
    // Recalculation in LevelSystem overwrites heroBaseDef (2). Apply only the configured difference.
    private int BaseDefense => Math.Max(0, (int)(Stat(2) * .3) + Data.Extra.Defense - 2)
        + Data.Levels.Take(S.Level).Sum(r => r.Defense) + Data.Extra.Armor * ExtraLevels
        + ArmorBonus + BonusDefense;
    public int Defense => BaseDefense * (100 + (Joined("mordred") ? 15 : 0) +
        (Joined("alwyn") && HeroFront ? 10 : 0)) / 100;
    public int PotionHeal => (int)(MaxHealth * Data.PotionRatio);
    public int Month => MonthAt(S.Week);
    public int Year => YearAt(S.Week);
    public string Season => Month switch { >= 3 and <= 5 => "春", >= 6 and <= 8 => "夏", >= 9 and <= 11 => "秋", _ => "冬" };
    public string Date => $"第 {Year} 年   {Season}  ·  {Month} 月   第 {S.Week % 4 + 1} 周";
    public Dialogue[] Pages => S.Stage switch
    {
        Stage.Opening => Data.Opening, Stage.Forest => Data.Forest, Stage.Growth => Data.Growth, Stage.Story => Scene.Lines,
        _ => throw new InvalidOperationException($"No dialogue for {S.Stage}.")
    };

    private Adventure(Chapter chapter, Journey state)
    {
        (Data, S) = (chapter, state);
        Courses = MakeCourses();
    }

    public static Adventure Begin(Chapter chapter, uint seed, bool classic = false) => NewRun(chapter,seed,classic,1);

    private static Adventure NewRun(Chapter chapter,uint seed,bool classic,int cycle)
    {
        var game=Begin(chapter,seed,classic,Guid.NewGuid());
        game.L.Cycle=cycle;
        if (chapter.CustomMain) game.S.Message=chapter.CampaignTitle;
        game.Dispatch("onGameStart");
        if (chapter.CustomMain)
        {
            game.TriggerGraph("game_start");
            game.PlayQueue(Stage.Village);
        }
        else if (cycle==1) game.Dispatch("onStoryNode","Opening","cutscene");
        return game;
    }

    internal static Adventure Begin(Chapter chapter,uint seed,bool classic,Guid run) => new(chapter, new Journey
    {
        Legacy = new Legacy { Run = run, Classic = classic, Seed = seed ^ 0x998cb57du },
        Guild = GuildState.Start(chapter.Guild, seed),
        Seed = seed, Level = chapter.Hero.Level, Experience = chapter.Hero.Experience,
        Health = chapter.Hero.Health, Gold = chapter.Hero.Gold, Potions = chapter.Hero.Potions
    });

    private string? _legacySource;
    private int _sourceVersion;
    public void Save(string path, bool preserve = false)
    {
        bool upgrade = _legacySource != null &&
            string.Equals(_legacySource, Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase);
        string? archive = upgrade ? $"{path}.v{_sourceVersion}-{Guid.NewGuid():N}.bak" :
            preserve && File.Exists(path) ? BackupName(path) : null;
        Documents.Commit(path, S, archive);
        if (upgrade) _legacySource = null;
    }

    public static string BackupName(string path) => $"{path}.{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.bak";

    public static Adventure Load(Chapter chapter, string path)
    {
        var s = Documents.ReadSave(File.ReadAllText(path), chapter.Guild, out int version);
        var game = new Adventure(chapter, s) { _sourceVersion = version };
        if (version < Journey.CurrentVersion) game._legacySource = Path.GetFullPath(path);
        game.ValidateState(path);
        return game;
    }

    internal void ValidateState(string path)
    {
        ValidateTrail(path);
        var s = S;
        var chapter = Data;
        if (!Enum.IsDefined(s.Stage) || s.Level < 1 || s.Level > LevelLimit ||
            s.Experience < 0 || s.Experience >= Rank.Experience || s.Health < 1 || s.Health > MaxHealth ||
            s.Gold < 0 || s.Potions < 0 || s.Potions > chapter.PotionLimit || s.Actions < 0 || s.Actions > s.Budget ||
            s.Budget is < 3 or > 12 || s.Week is < 0 or > int.MaxValue - 50 || s.Mood is < 0 or > 100 || s.Fatigue is < 0 or > 100 ||
            s.Strength < 5 || s.Constitution < 5 || s.Visits < 0 || s.Wins < 0 || s.Wins > s.Visits ||
            (s.Stage == Stage.Battle) != (s.Fight != null) || (s.Stage == Stage.Report) != (s.Report != null) ||
            s.Page < 0 || s.Page >= (s.Stage is Stage.Opening or Stage.Forest or Stage.Growth or Stage.Story ? Pages.Length : 1))
            throw new InvalidDataException($"Invalid campaign or version in {path}.");

        if (s.Fight is { } b && (b.Monster < 0 || b.Monster >= chapter.Foes.Length || b.Round < 1 ||
            b.Health < 1 || b.Health > Foe.Hp || b.Energy < 0 || b.Energy > Rules.EnergyMax ||
            b.Combo < 0 || b.Combo > Rules.ComboMaxLevel || b.Poison < 0 ||
            b.Cooldown < 0 || b.Cooldown > chapter.Skills[Move.Skill].Max(x => x.Cooldown) || b.Power < 0 ||
            !ValidIntent(b)))
            throw new InvalidDataException($"Invalid encounter in {path}.");
        if (s.Report is { } r && (r.Monster < 0 || r.Monster >= chapter.Foes.Length || r.Rounds < 1 || !Enum.IsDefined(r.Outcome)))
            throw new InvalidDataException($"Invalid battle report in {path}.");
        ValidateBoss(path);
        ValidateSpecialBoss(path);
        ValidateStory(path);
        ValidateLine(path);
        ValidateGuild(path);
        ValidateLegacy(path);
        ValidateArts(path);
        if (s.Original is { } original && (original.Minutes < 0 ||
            original.Kills < 0 || original.Kills > L.Kills-S.Wins ||
            original.Task is { } task && (task.Name.Length is 0 or > 18 || task.Brief is { Length: 0 or > 112 }) ||
            original.Meetings.Any(key=>!Data.Meetings.Contains(key)) ||
            original.Awards.Distinct().Count() != original.Awards.Length ||
            original.Awards.Any(k => !Data.Awards.Any(a => a.Key == k))))
            throw new InvalidDataException($"Invalid original save record in {path}.");
    }

    // The saved generator state also covers dodges and loot, so loading cannot reroll an intent.
    private static uint NextSeed(uint seed) => unchecked(1664525u * seed + 1013904223u);
    private double Roll()
    {
        S.Seed = NextSeed(S.Seed);
        return S.Seed / 4294967296d;
    }
    private int Draw(int count) => (int)(Roll() * count);

    public void ReadPage(bool skip = false)
    {
        if (StoryBranch) throw new InvalidOperationException("Choose a story route before continuing.");
        var pages=Pages;
        int count = pages.Length;
        int end = skip ? count : S.Page + 1;
        for (int i=S.Page;i<end;i++)
            if (pages[i].After is string text)
                Data.Commands[text].Apply(this);
        if (skip && S.Stage==Stage.Story && Data.Extra.Graphs.TryGetValue(CurrentScene,out var node) && node.Type=="branch")
            S.Page=count-1;
        else if (!skip && S.Page + 1 < count) S.Page++;
        else
        {
            S.Page = 0;
            switch (S.Stage)
            {
                case Stage.Forest:
                    AfterScene("Forest");
                    ZoneStories("woods",true);
                    MeetElena("woods", true);
                    ChooseGroup();
                    EncounterStories();
                    PlayQueue(Stage.Battle);
                    break;
                case Stage.Story: EndScene(); break;
                case Stage.Growth: PlayQueue(Stage.Village); break;
                case Stage.Opening:
                    AfterScene("Opening");
                    TriggerGraph("game_start");
                    PlayQueue(Stage.Village);
                    break;
                default: throw new InvalidOperationException("Unexpected dialogue stage.");
            }
        }
    }

    public double TrainingFactor =>
        FatigueTier.Rate * MoodTier.Rate *
        (1 + TrainingBonus / 100d);

    public bool Can(Errand task) => S.Stage == Stage.Village && task switch
    {
        Errand.Smith => GateReason(SmithJob.Id) == "" && S.Actions >= SmithJob.Cost && Patience >= Attention(SmithJob.Id) && S.Fatigue < 80,
        Errand.Study => TrainingReason(Courses.Single(c => c.Key == "combat")) == "",
        Errand.Inn => GateReason(InnRest.Id) == "" && S.Actions >= InnRest.Cost && Patience >= Attention(InnRest.Id) && S.Gold >= InnRest.Gold,
        Errand.Lodge => S.Health < MaxHealth && S.Gold >= InnPrice,
        Errand.Shop => S.Gold >= PotionPrice && S.Potions < Data.PotionLimit,
        Errand.NextWeek => true,
        _ => throw new ArgumentOutOfRangeException(nameof(task))
    };

    private void RestAndMood(int fatigue, int mood)
    {
        S.Fatigue = Math.Clamp(S.Fatigue + fatigue, 0, 100);
        S.Mood = Math.Clamp(S.Mood + mood, 0, 100);
    }

    public void Do(Errand task)
    {
        if (!Can(task)) throw new InvalidOperationException($"Unavailable activity: {task}.");
        double factor = TrainingFactor;
        switch (task)
        {
            case Errand.Smith:
                S.Actions -= SmithJob.Cost;
                G.Patience -= Attention(SmithJob.Id);
                S.Gold += SmithJob.Income;
                double gain = AddStat(0, factor * SmithJob.Stats["STR"]);
                RestAndMood(SmithJob.Fatigue, SmithJob.Mood);
                Announce($"{Shopkeeper.Name}递来一袋工钱。金币 +{SmithJob.Income}，力量 +{gain:0.##}，疲劳 {SmithJob.Fatigue:+0;-0;0}，心情 {SmithJob.Mood:+0;-0;0}。");
                break;
            case Errand.Study:
                Train("combat");
                break;
            case Errand.Inn:
                S.Actions -= InnRest.Cost;
                G.Patience -= Attention(InnRest.Id);
                S.Gold -= InnRest.Gold;
                S.Health = MaxHealth;
                RestAndMood(InnRest.Fatigue, InnRest.Mood);
                Announce($"在旅店睡了个好觉。生命已回满，疲劳 {InnRest.Fatigue:+0;-0;0}，心情 {InnRest.Mood:+0;-0;0}。");
                InnDream();
                break;
            case Errand.Lodge:
                int price = InnPrice, restored = MaxHealth - S.Health;
                S.Gold -= price;
                S.Health = MaxHealth;
                Announce($"在{Data.Schedule.InnName}过夜，花费 {price} 金，恢复 {restored} 点生命。");
                InnDream();
                break;
            case Errand.Shop:
                S.Gold -= PotionPrice;
                S.Potions++;
                Announce($"购入一瓶{Data.Schedule.PotionName}。战斗中使用可恢复 {PotionHeal} 点生命。");
                Dispatch("onItemBuy",item:"consumable_potion",price:PotionPrice);
                TriggerGraph("item_purchased|consumable_potion");
                PlayQueue(Stage.Village);
                break;
            case Errand.NextWeek:
                S.Week++;
                if (S.Week % 4 == 0) RestAndMood(-10, 5);
                int bonus = S.Mood >= 80 ? 2 : S.Mood >= 50 ? 0 : -2;
                S.Actions = S.Budget = Math.Max(3, 10 + bonus - S.Fatigue / 30);
                BeginWeek();
                break;
        }
    }

    public void ReturnHome()
    {
        var report = S.Report ?? throw new InvalidOperationException("No battle to settle.");
        Announce(report.Outcome switch
        {
            Outcome.Victory => $"击败了{Data.Foes[report.Monster].Name}。经验 +{report.Experience}，金币 +{report.Gold}。",
            Outcome.Defeat => "你在女神像下醒来。生命已恢复，金币、装备和祝福已遗失。",
            Outcome.Escape => "你安全撤退了。可以去旅店恢复生命，再做准备。",
            _ => throw new InvalidDataException("Unknown outcome.")
        });
        S.Report = null;
        if (P.Story.Graph?.Fight is { } fight) FinishScriptFight(fight,report);
        else if (report.Outcome == Outcome.Victory) AfterVictory(report);
        else
        {
            // The goddess revives the hero after every defeat. EndScene records
            // one history entry even when the player has seen this scene before.
            if (report.Outcome == Outcome.Defeat) P.Queue.Add("revival");
            PlayQueue(Stage.Village);
        }
    }
}
