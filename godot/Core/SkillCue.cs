using System.IO;

namespace DragonRidge;

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter<FlareKind>))]
public enum FlareKind
{
    Default, Power, Whirlwind, Cry, Break, Vital, Rally, Guard, Restore, Blessing, Poison, Burn,
    LastStand, Awakening, Legend
}

public record SkillCue(string? Sound, FlareKind Graphic)
{
    internal static SkillCue Parse(string? sound,string? visual,string origin)
    {
        // SkillEffects.json calls the Last Stand cue sfx_boss. Its synth track
        // uses the skill ID, separate from boss death and victory sounds.
        if (sound=="sfx_boss") sound="sfx_skill_last_stand";
        if (sound!=null && !SoundCue.OneShot(sound))
            throw new InvalidDataException($"Unknown sfxKey {sound} in {origin}.");
        var graphic=visual switch
        {
            null=>FlareKind.Default,
            "vfx_heavy_strike"=>FlareKind.Power,
            "vfx_whirlwind"=>FlareKind.Whirlwind,
            "vfx_battle_cry"=>FlareKind.Cry,
            "vfx_last_stand"=>FlareKind.LastStand,
            "vfx_dragon_awakening"=>FlareKind.Awakening,
            "vfx_legend_strike"=>FlareKind.Legend,
            "vfx_armor_break"=>FlareKind.Break,
            "vfx_vital_strike"=>FlareKind.Vital,
            "vfx_pre_battle_rally"=>FlareKind.Rally,
            "vfx_guard"=>FlareKind.Guard,
            "vfx_heal"=>FlareKind.Restore,
            "vfx_blessing"=>FlareKind.Blessing,
            "vfx_poison"=>FlareKind.Poison,
            "vfx_burn"=>FlareKind.Burn,
            _=>throw new InvalidDataException($"Unknown vfxKey {visual} in {origin}.")
        };
        return new(sound,graphic);
    }
}

public sealed partial class Adventure
{
    public SkillCue? Presentation(Move move,string actor="")
    {
        if (move!=Move.Custom && !Data.Skills.ContainsKey(move)) return null;
        string effect=move==Move.Custom ? Art(actor).Effect : Data.Extra.Effects[AtLevel(move).Key];
        return Data.Extra.SkillCues.TryGetValue(effect,out var cue) ? cue : null;
    }
}
