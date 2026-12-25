using DragonRidge;

static class MovieCases
{
    public static void Verify(string path,Action<bool,string> check)
    {
        var m=new TestMod(path+".movies");
        m.Use("SkillCinematicConfig");
        const string table="SkillCinematicConfig";
        m.Table(table,"""{"skill_dragon_awakening":{"file":"skill_last_stand.mp4","muted":true}}""");
        var data=m.Load();
        check(data.Variant=="" && data.Movies["skill_dragon_awakening"] is {Muted:true,Source:"res://Clips/skill_last_stand.ogv"},
            "cinematic-only redirect does not fork gameplay");
        m.Table(table,"""{"skill_dragon_awakening":{"file":"../x.mp4"}}""");
        m.Reject("../x.mp4",check);
        m.Table(table,"""{"skill_dragon_awakening":{"muted":"1"}}""");
        m.Reject("muted",check);
        m.Table(table,"""{"skill_dragon_awakening":{"file":"wind.ogv"}}""");
        m.Reject("wind.ogv",check);
        const string asset="assets/skillvfx/wind.ogv";
        m.Write(asset,new string('a',200));
        m.Reject("Theora",check);
        string input=Path.Combine(AppContext.BaseDirectory,"skill_last_stand.ogv");
        string clip=Path.GetFullPath(Path.Combine(m.Root,"Mods","Patch",asset));
        var original=File.ReadAllBytes(input);
        File.WriteAllBytes(clip,original[..^1]);
        m.Reject("Theora",check);
        File.WriteAllBytes(clip,original);
        data=m.Load();
        check(data.Variant=="" && data.Movies["skill_dragon_awakening"].Prepare(path,null)==clip,
            "external Ogg Theora accepted without an importer");
        m.Table(table,"""{"skill_dragon_awakening":{"file":"skill_last_stand.mp4"}}""");
        m.Reject("Unreferenced",check);
        m.Write("assets/skillvfx/home.mp4",new string('a',60));
        m.Reject("MP4",check);
        Console.WriteLine("PASS cinematic remapping, native OGV, truncated files, paths, mute validation and save namespace");
    }
}
