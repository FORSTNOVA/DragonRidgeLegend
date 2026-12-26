using System;
using System.Linq;

namespace DragonRidge;

public sealed partial class Adventure
{
    public string Insight
    {
        get
        {
            if (S.Stage == Stage.Report) return "战斗已结束，可点开下方任意一条记录回顾详情。";
            if (Stat(3) < 30) return "智力达到 30 时可看穿前排敌人的防御、闪避和招式。";
            string Profile(Monster m, int defense) =>
                $"{m.Name}    防御 {defense}    闪避 {Math.Min(1, Rules.DodgeBaseChance + m.Dodge):0.#%}    {AbilityName(m)}";
            if (InFormation)
                return string.Join("\n", FormationViews().Select(u =>
                    !u.Front && HasRear && Stat(3) < 60 ? $"{u.Slot+1}号  智力达到 60 时可洞察后排。" :
                    $"{u.Slot+1}号  " + Profile(u.Foe, u.Defense)));
            string front = Airborne ? $"前排  {EscortFoe.Name} ×{Dragon.Guards.Count}    防御 {string.Join(" · ", Dragon.Guards.Select(DefenseOf))}    生命 {EscortHealth}" :
                (HasRear ? "前排  " : "") + Profile(Foe, EnemyDefense);
            if (!HasRear) return front;
            return front + "\n" + (Stat(3) >= 60 ? "后排  " + (Airborne ? Profile(Foe, EnemyDefense) : Profile(Rear, Escorted ? GuardDefense(0) : ReserveDefense)) : "智力达到 60 时可进一步洞察后排。");
        }
    }

    public bool CanPeek => S.Stage == Stage.Battle && Stat(3) >= 50 && L.Forecast.Length == 0;
    public string Prediction => L.Forecast.Length > 0 ? L.Forecast :
        S.Stage == Stage.Report ? "本场没有使用预测。" :
        CanPeek ? "每场限一次。预演此刻防御或解除眩晕的结果，改变行动后结果也会变化。" :
        "智力达到 50 时可预演一次防御行动。";

    public void Peek()
    {
        if (!CanPeek) throw new InvalidOperationException("Tactical forecast unavailable.");
        // Replay the complete turn on a copy, including both saved random number streams.
        var preview = new Adventure(Data, Documents.Copy(S)) { _preview=true };
        bool stunned = preview.Can(Move.Recover);
        preview.Act(stunned ? Move.Recover : Move.Guard);
        string result = preview.S.Report?.Outcome switch
        {
            Outcome.Defeat => "你将力竭倒下",
            Outcome.Victory => "此战将获胜",
            null => $"剩余生命 {preview.S.Health}，下回合{preview.Foe.Name}将使出「{preview.Telegraph}」",
            _ => throw new InvalidOperationException("Unexpected forecast outcome.")
        };
        L.Forecast = $"第 {Round} 回合若选择{(stunned ? "恢复行动" : GuardName)}，{result}。";
    }
}
