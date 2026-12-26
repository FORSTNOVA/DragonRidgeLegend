namespace DragonRidge;

public enum Stage { Opening, Village, Forest, Battle, Report, Growth, Story, Answer, Choice, Finale, Weekly, Crossroad }
public enum Move { Strike, Guard, Potion, Skill, Escape, Wheel, Cry, Counter, Break, Awaken, Vital, Legend, Rally, Recover, Assist, Custom }
public enum Intent { Attack, Critical, Rush, Poison, Prepare, Heavy, Special, Frenzy, Claws, Barrage, Roar, Breath, FallingFire, Exhaust, Chaos, Hesitate, Pattern }
public enum Outcome { Victory, Defeat, Escape }
public enum Errand { Smith, Study, Inn, Lodge, Shop, NextWeek }

public sealed class Journey
{
    public const int CurrentVersion = 4;
    public int Version { get; init; } = CurrentVersion;
    public required Legacy Legacy { get; init; }
    public required GuildState Guild { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public OriginalRecord? Original { get; set; }
    public Trail Path { get; set; } = new();
    public required uint Seed { get; set; }
    public Stage Stage { get; set; } = Stage.Opening;
    public int Page { get; set; }
    public int Week { get; set; }
    public int Actions { get; set; } = 10;
    public int Budget { get; set; } = 10;
    public int Mood { get; set; } = 100;
    public int Fatigue { get; set; }
    public double Strength { get; set; } = 5;
    public double Constitution { get; set; } = 5;
    public int Level { get; set; } = 1;
    public int Experience { get; set; }
    public required int Health { get; set; }
    public required int Gold { get; set; }
    public required int Potions { get; set; }
    public int Visits { get; set; }
    public int Wins { get; set; }
    public Encounter? Fight { get; set; }
    public Report? Report { get; set; }
    public string Message { get; set; } = "艾伦长老送你到了村口。准备好后，去低语森林试试身手吧。";
}

public sealed class Encounter
{
    public required int Monster { get; set; }
    public required int Health { get; set; }
    public required int Energy { get; set; }
    public int Round { get; set; } = 1;
    public int Combo { get; set; }
    public int Poison { get; set; }
    public int Cooldown { get; set; }
    public Intent Intent { get; set; }
    public int Power { get; set; }
    public string Log { get; set; } = "";
}

public record Report(Outcome Outcome, int Monster, int Rounds, int Experience, int Gold, int Potions,
    int NewLevel, string LastMove);
public record Exchange(Move Move, int Damage, bool Critical, int Heal, Intent Response,
    int Received, int Poison, bool Dodged, bool Countered, int EnergyAfterMove, string ActionText, string Summary,
    string Target, int Splash, RearBlow? Support, int Burn, int Victims, TurnEvents Events);

// These facts describe a single resolved exchange, even after the encounter has
// been replaced on victory or a phase transition. They are never saved.
public sealed record TurnEvents
{
    public RankHit? Hits { get; internal set; }
    public int TargetHealth { get; internal set; }
    public bool Interrupted { get; internal set; }
    public bool Missed { get; internal set; }
    public bool FirstHit { get; internal set; }
    public int CriticalStreak { get; internal set; }
    public int BrokenCombo { get; internal set; }
    public bool BleedTick { get; internal set; }
    public bool Stunned { get; internal set; }
    public bool Poisoned { get; internal set; }
    public bool Burned { get; internal set; }
    public bool ShieldBroken { get; internal set; }
    public bool EnergyFull { get; internal set; }
    public bool EnemyFell { get; internal set; }
}
public record RearBlow(string Target, string Action, int Damage, bool Dodged, RearBlow? Next = null, int Slot = 0)
{
    public RearBlow Append(RearBlow blow) => this with { Next = Next == null ? blow : Next.Append(blow) };
}
