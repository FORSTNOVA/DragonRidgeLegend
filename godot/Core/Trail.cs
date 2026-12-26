using System.Collections.Generic;

namespace DragonRidge;

public sealed class Trail
{
    public StoryProgress Story { get; set; } = new();
    public int Town { get; set; }
    public string Region { get; set; } = "woods";
    public HashSet<int> Defeated { get; set; } = [];
    // Global compendium entries cannot establish which of two pools was cleared.
    public Dictionary<string,HashSet<int>> RegionalWins { get; set; } = [];
    public HashSet<string> Entered { get; set; } = [];
    public List<string> Read { get; set; } = [];
    public List<string> Queue { get; set; } = [];
    public Stage Resume { get; set; } = Stage.Village;
    public Dictionary<string, int> Attempts { get; set; } = [];
    public string Ending { get; set; } = "";
    public HashSet<string> Endings { get; set; } = [];
    public bool HasBlade { get; set; }
    public int Armor { get; set; }
    public List<int> Formation { get; set; } = [];
    public CombatState Effects { get; set; } = new();
}

public sealed class CombatState
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EnemyLine? Line { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public BossClock? Boss { get; set; }
    public HashSet<string> ShownClips { get; set; } = [];
    public ArtTimers Arts { get; set; }=new();
    public Wounds Wounds { get; set; }=new();
    public Wounds Reserve { get; set; }=new();
    public int Phase { get; set; } = 1;
    public int Excess { get; set; }
    public int Frenzy { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int SpecialTurn { get; set; }
    public int EnrageAttack { get; set; }
    public bool UltimateUsed { get; set; }
    // A bit per Move, excluding the existing ultimate flag in older saves.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int SpentArts { get; set; }
    public int Stun { get; set; }
    public int Armor { get; set; }
    public int Bleed { get; set; }
    public int Cry { get; set; }
    public int Shatter { get; set; }
    public int Awake { get; set; }
    public int Rally { get; set; }
    public Dictionary<Move,int> Timers { get; set; } = [];
    public List<int> Fallen { get; set; } = [];
    public int TotalRounds { get; set; }
}
