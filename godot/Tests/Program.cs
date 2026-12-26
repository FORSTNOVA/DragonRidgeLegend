using DragonRidge;
using System.Text.Json;

if (args is ["--mod-fields"])
{
    BindingCases.Run();
    return;
}

if (args is ["--web-audio"])
{
    AudioReference.Compare();
    return;
}

var chapter = Chapter.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Chapter.json")));
var path = Path.Combine(Path.GetTempPath(), $"forest-{Guid.NewGuid():N}.json");
int checks = 0;
void Check(bool condition, string note)
{
    checks++;
    if (!condition) throw new Exception("FAILED: " + note);
}
if (args is ["--special"])
{
    SpecialBossCases.Verify(path,Check);
    Console.WriteLine($"PASS {checks} special boss checks");
    return;
}
if (args is ["--dragon"])
{
    DragonCases.Verify(chapter,path,Check);
    Console.WriteLine($"PASS {checks} dragon checks");
    return;
}
if (args is ["--tactics"])
{
    Tactics.Verify(chapter,path,Check);
    Console.WriteLine($"PASS {checks} tactical checks");
    return;
}
if (args is ["--original-addons",var runtimePath,var cssAddon,var tsAddon])
{
    AddonCases.OriginalAddons(path,runtimePath,cssAddon,tsAddon,Check);
    Console.WriteLine($"PASS {checks} third-party addon checks");
    return;
}
if (args is ["--original-page",var pageSource,var pageRuntime])
{
    LanternCases.OriginalPage(path,pageSource,pageRuntime,Check);
    Console.WriteLine($"PASS {checks} original page checks");
    return;
}
if (args is ["--lantern",var lanternDirectory,var lanternRuntime])
{
    LanternCases.Verify(path,lanternDirectory,lanternRuntime,Check);
    Console.WriteLine($"PASS {checks} Electron session checks");
    return;
}
if (args is ["--addons",var nativeDirectory,var electron])
{
    AddonCases.Verify(path,nativeDirectory,electron,Check);
    Console.WriteLine($"PASS {checks} Electron addon checks");
    return;
}
if (args is ["--plugins",var directory])
{
    RuntimeCases.Native(path,directory,Check);
    Console.WriteLine($"PASS {checks} native plugin checks");
    return;
}
if (args is ["--scripts"])
{
    ScriptCases.Verify(path,Check);
    Console.WriteLine($"PASS {checks} script checks");
    return;
}
if (args is ["--extensions"])
{
    ScriptCases.Verify(path,Check);
    GraphCases.Verify(path,Check);
    ArtCases.Verify(path,Check);
    EnglishCases.Verify(chapter,path,Check);
    Console.WriteLine($"PASS {checks} extension checks");
    return;
}
Adventure BeginFight(uint seed)
{
    var a = Adventure.Begin(chapter, seed);
    a.ReadPage(true);
    a.Depart();
    a.ReadPage(true);
    return a;
}
var game = Adventure.Begin(chapter, 700);
Check(game.MaxHealth == 57 && game.S.Health == 50 && game.Attack == 8 && game.Defense == 1, "opening stats");
for(int page = 0; page < 8; page++)
{
    Check(game.S.Stage == Stage.Opening && game.S.Page == page, "dialogue order");
    game.ReadPage();
}
Check(game.S.Actions == 10 && game.Date == "第 1 年   春  ·  3 月   第 1 周", "first week");
game.Do(Errand.Smith);
game.Do(Errand.Study);
Check(Math.Abs(game.S.Strength - 7.16) < .001 && game.S.Gold == 60 && game.S.Actions == 6, "mood multiplier");
game.Do(Errand.Inn);
Check(game.S.Health == game.MaxHealth && game.InnPrice == 31 && game.InnRest.Gold == 30 && game.S.Gold == 30 && game.S.Actions == 5, "day rest");
game.Do(Errand.Shop);
Check(game.PotionPrice == 24 && game.S.Gold == 6 && game.S.Potions == 4 && !game.Can(Errand.Shop), "shop");
game.Depart();
Check(game.S.Actions == 3 && game.S.Stage == Stage.Forest && !game.CanGo(game.Area), "one AP charge");
game.ReadPage();
game.Save(path);
game = Adventure.Load(chapter, path);
Check(game.S.Page == 1 && game.S.Actions == 3, "resuming forest");
game.ReadPage();
Check(game.Foe.Key == "forest_boar" && game.S.Actions == 3, "seed 700 samples boar");
Console.WriteLine($"seed 700: {game.Foe.Key}, {game.Battle.Intent} {game.Incoming(false)}");
Check(!game.Can(Move.Potion) && !game.Can(Move.Skill), "full health, no skills");
game.Save(path);
var copy = Adventure.Load(chapter, path);
Check(copy.Battle.Intent == game.Battle.Intent && copy.Incoming(false) == game.Incoming(false), "intent retained");
Check(game.Act(Move.Strike) == copy.Act(Move.Strike), "turn reproducible");
while(game.S.Stage == Stage.Battle) game.Act(Move.Strike);
Check(game.S.Report!.Outcome == Outcome.Victory && game.S.Experience == 22, "settlement");
game.Save(path);
var paid = game.S.Gold;
game = Adventure.Load(chapter, path);
game.ReturnHome();
Check(game.S.Gold == paid && game.S.Wins == 1 && game.S.Report == null, "no duplicate rewards");
game.Depart();
void FinishDialogue(Adventure run)
{
    while (run.S.Stage is Stage.Story or Stage.Answer)
    {
        if (run.S.Stage == Stage.Answer) run.Reply(0);
        else run.ReadPage(true);
    }
}
FinishDialogue(game);
Check(game.S.Stage == Stage.Battle && game.S.Actions == 1, "no repeated forest introduction");
while(game.S.Stage == Stage.Battle) game.Act(Move.Strike);
game.ReturnHome();
if (game.S.Stage == Stage.Growth) game.ReadPage(true);
FinishDialogue(game);
Check(!game.CanGo(game.Area), "AP lock");
ChapterRoute.PassWeek(game);
Check(game.S.Actions == 12 && game.CanGo(game.Area), "week recovers AP");
var counts = new int[3];
var intents = new HashSet<Intent>();
int dead = 0, fled = 0;
for(uint seed = 0; seed < 3000; seed++)
{
    var a = BeginFight(seed);
    counts[a.Battle.Monster]++;
    for(int i = 0; a.S.Stage == Stage.Battle; i++)
    {
        Check(i < 100, "battle must terminate");
        int expected = a.Incoming(false);
        var intent = a.Battle.Intent;
        intents.Add(intent);
        var turn = a.Act(Move.Strike);
        Check(turn.Response == intent, "promised intent");
        if (turn.Countered && !turn.Dodged) Check(turn.Received == expected, "announced damage");
        if (intent == Intent.Prepare && turn.Countered)
            Check(a.Battle.Intent == Intent.Heavy, "charge followed by heavy attack");
    }
    if (a.S.Report!.Outcome == Outcome.Defeat) dead++;
    else Check(a.S.Report.Gold >= chapter.Foes[a.S.Report.Monster].GoldMin, "positive rewards");
    var b = BeginFight(seed);
    var blocked = b.Incoming(true);
    var guard = b.Act(Move.Guard);
    if (!guard.Dodged) Check(guard.Received == blocked, "guard effect");
    b.Act(Move.Escape);
    if(b.S.Report?.Outcome == Outcome.Escape) fled++;
}
Check(counts.All(count=>count>500) && intents.Count == 6 && fled is > 1000 and < 2200, "encounters and intents");
var loss = BeginFight(700);
while(loss.S.Stage == Stage.Battle) loss.Act(Move.Guard);
Check(loss.S.Report!.Outcome == Outcome.Defeat && loss.S.Gold == 0 && loss.S.Health == loss.MaxHealth, "death");
loss.ReturnHome();
Check(loss.S.Stage == Stage.Story && loss.CurrentScene == "revival", "first defeat at the statue");
FinishDialogue(loss);
Check(loss.CanGo(loss.Area), "recover after defeat");
var growth = BeginFight(250);
var drink = growth.Act(Move.Potion);
Check(drink.Heal == 7 && growth.S.Potions == 2, "potion clamps healing and uses a turn");
for(int rounds = 0; growth.S.Stage != Stage.Growth; rounds++)
{
    Check(rounds < 40, "level up");
    if (growth.S.Stage == Stage.Report) growth.ReturnHome();
    if (growth.S.Stage == Stage.Village) growth.Depart();
    FinishDialogue(growth);
    if (growth.S.Stage == Stage.Battle) growth.Act(Move.Strike);
}
Check(growth.S.Health == 75 && growth.S.Level == 2 && growth.Attack == 10 && growth.Defense == 2, "level curve");
growth.ReadPage(true);
FinishDialogue(growth);
growth.Depart();
FinishDialogue(growth);
Check(growth.Can(Move.Skill), "skill unlock");
growth.Act(Move.Skill);
if (growth.S.Stage == Stage.Battle) Check(!growth.Can(Move.Skill), "cooldown");
File.WriteAllText(path, "{\"Version\":1}");
try
{
    Adventure.Load(chapter, path);
    throw new Exception("Invalid save accepted");
}
catch (JsonException ex) when (ex.Message.Contains("required")) { Check(ex.Message.Contains("Seed"), "reports missing fields"); }
var night = Adventure.Begin(chapter,700);
night.ReadPage(true);
night.Do(Errand.Smith);
night.S.Health=night.MaxHealth;
Check(!night.Can(Errand.Lodge) && night.Can(Errand.Inn),"full health may rest on schedule but cannot pay for healing");
night.S.Health=1;
night.S.Actions=0;
Check(!night.Can(Errand.Inn) && night.Can(Errand.Lodge) && night.Greeting("martha").Contains("伤口"),"overnight at zero AP");
night.Do(Errand.Lodge);
Check(night.S.Health==night.MaxHealth && night.S.Gold==29 && night.S.Actions==0 && night.S.Fatigue==4 && night.S.Mood==97 &&
    !night.Can(Errand.Lodge),"overnight heals without schedule rewards");
SynthCases.Verify(chapter,Check);
OriginalCases.Verify(chapter,path,Check);
SaveBoundary.Verify(chapter,path,Check);
TransferCases.Verify(chapter,path,Check);
ExtensionCases.Verify(path, Check);
OriginalMods.Verify(path, Check);
FormationCases.Verify(path, Check);
AdvancedMods.Verify(chapter, path, Check);
CatalogCases.Verify(chapter, path, Check);
EnglishCases.Verify(chapter,path,Check);
PlotCases.Verify(chapter, path, Check);
ActionCases.Verify(path,Check);
ScriptCases.Verify(path,Check);
GraphCases.Verify(path,Check);
ArtCases.Verify(path,Check);
InterludeCases.Verify(path,Check);
NamespaceCases.Verify(path,Check);
ProgressCases.Verify(path, Check);
ScenarioCases.Verify(path, Check);
BattleModCases.Verify(path, Check);
ReachCases.Verify(chapter,path,Check);
MovieCases.Verify(path, Check);
Tactics.Verify(chapter, path, Check);
DragonCases.Verify(chapter, path, Check);
FinalBattle.Verify(chapter, path, Check);
Campaign.Execute(chapter, path, Check);
Company.Verify(chapter, path, Check);
WeeklyEvents.Verify(chapter, path, Check);
File.Delete(path);
Console.WriteLine($"PASS {checks} checks; monsters {string.Join('/',counts)}, 6 intents, {fled} escapes, {dead} defeats in 3000 attack-only runs.");
