using System;
using System.Linq;

namespace DragonRidge;

// This demo has its own save. Generate it from a fresh run, using only commands
// available in town and in combat. In particular no invitations or exams are granted.
public static class CompanionRoute
{
    public const uint AmbushSeed = 702;

    public static Adventure Prepare(Chapter data, uint seed)
    {
        var run = Adventure.Begin(data, seed);
        for (int i = 0; i < 1200; i++)
        {
            if (run.S.Stage == Stage.Village && ChapterRoute.Route(run) == "peak")
            {
                run.Travel(1);
                TrainAndVisit(run);
                return run;
            }
            ChapterRoute.Step(run,0);
        }
        throw new InvalidOperationException("The company could not reach the capital.");
    }

    private static void TrainAndVisit(Adventure run)
    {
        var bond = run.Relation("elena");
        for (int day = 0; day < 500; day++)
        {
            if (run.S.Stage is Stage.Story or Stage.Growth or Stage.Crossroad) ChapterRoute.Step(run, 0);
            else if (run.Exams.Any(run.CanResit)) run.Resit(run.Exams.First(run.CanResit).Grade);
            else if (run.S.Actions == 0) ChapterRoute.PassWeek(run);
            else if (!bond.Talked && bond.Closeness < 30) run.Talk("elena","gen_chat");
            else if (run.Outings.Any(CanVisit))
                run.Socialize("elena",run.Outings.Last(CanVisit).Key);
            else if (run.S.Fatigue >= 32) run.Train("home");
            else if (run.BaseStat(1) < 55) run.Train("agility");
            else if (run.BaseStat(5) < 55) run.Train("will");
            else if (run.BaseStat(4) < 55) run.Train("charm");
            else if (run.BaseStat(0) < 55) run.Train("strength");
            else if (!run.G.Passed.Contains("A") || bond.Closeness < 30 || run.S.Actions < 5) ChapterRoute.PassWeek(run);
            else if (run.S.Health < run.MaxHealth) run.Do(Errand.Inn);
            else return;
        }
        throw new InvalidOperationException($"Training stalled at week {run.S.Week}, {run.S.Stage}.");

        bool CanVisit(Outing o) => bond.Closeness < 30 && run.SocialReason("elena",o) == "";
    }

    public static Adventure Start(Chapter data)
    {
        var run = Prepare(data,AmbushSeed);
        foreach (var member in run.Companions)
        {
            run.ChangeParty(member.Key);
            run.ReadPage(true);
        }
        run.Depart("boulder_pass");
        if (run.S.Stage != Stage.Battle || !run.HasRear)
            throw new InvalidOperationException("Company demo requires the pass ambush.");
        return run;
    }
}
