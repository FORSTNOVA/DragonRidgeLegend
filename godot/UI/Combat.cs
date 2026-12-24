using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using H = Godot.HorizontalAlignment;

namespace DragonRidge;

public partial class Main
{
    private Control _player = null!, _opponent = null!;
    private Label _feed = null!, _hpText = null!, _foeText = null!, _energyText = null!, _streak = null!;
    private ColorRect _hpBar = null!, _foeBar = null!, _energyBar = null!;
    private const float Ground = 557;
    private float PlayerX => _player.Position.X;
    private float FoeX => _opponent.Position.X;
    private Control _wing = null!, _reserve = null!;
    private string _wingId = "";

    private void Combat()
    {
        string target = _game.TargetKey;
        CombatView(target == "hero" ? "" : target);
    }

    private void SetWing(string id)
    {
        _wingId = id;
        bool forward = !_game.HeroFront;
        _wing = Surface(_page,forward ? 517 : 349,forward ? Ground : 507,1,1);
        Fighter(_wing,"Allies",_game.Member(id).Frame,0,0,forward ? 294 : 214,forward ? 280 : 212);
    }

    private void CombatView(string acting)
    {
        Refresh("Battle", _game.Area.Art, .73f, .66f);
        var b = _game.Battle;
        var foe = _game.Foe;
        bool party = _game.Team.Allies.Count != 0;
        bool pair = _game.HasRear;
        _wingId = "";
        var live = _game.Team.Allies.Where(p => p.Value.Hp > 0).Select(p => p.Key).ToArray();
        if (live.Length > 0)
        {
            string partner = acting != "" ? acting : live.OrderByDescending(_game.InFront).First();
            if (_game.HeroFront) SetWing(partner);
            _player = Surface(_page, _game.HeroFront ? 512 : 347, _game.HeroFront ? Ground : 507, 1, 1);
            Fighter(_player, "Fighters", 0, 0, 0, _game.HeroFront ? 284 : 210, _game.HeroFront ? 270 : 200);
            if (!_game.HeroFront) SetWing(partner);
        }
        else
        {
            _player = Surface(_page, party ? 460 : 383, Ground, 1, 1);
            Fighter(_player,"Fighters",0,0,0,362,345);
        }
        if (pair)
        {
            _reserve = Surface(_page,1194,507,1,1);
            Enemy(_reserve,_game.Rear,0,0,200,205);
            Box(1059,206,200,65,.91f);
            Center($"{_game.Rear.Name}  {_game.RearHealth}/{_game.Rear.Hp}",1059,208,200,30,16,Amber);
            string pressure = _game.Team.ReserveBleed > 0 ? $"后排追击  ·  流血 {_game.Team.ReserveBleed}" : "存活时追加攻击";
            Center(pressure,1059,239,200,26,15,Coral);
        }
        _opponent = Surface(_page, pair ? 985 : 1058, Ground, 1, 1);
        float width = foe.Key switch
        {
            "shadow_slime" => 266, "forest_boar" => 413, "goblin_scout" => 339, "fire_lizard" => 309,
            "netharion" => 462, _ => foe.Boss ? 424 : 375
        };
        Enemy(_opponent, foe, 0, 0, pair ? 302 : width, foe.Boss ? 354 : 325);
        if (party) TeamBar();

        Box(47, 37, 448, 157, .91f);
        Type($"{_data.Hero.Name}   Lv. {Hero.Level}", 73, 52, 223, 44, 28, Cream, H.Left, true);
        _hpText = Type($"生命  {Hero.Health} / {_game.MaxHealth}", 270, 57, 198, 39, 20, Mint, H.Right);
        _hpBar = Gauge(74, 106, 394, 14, Hero.Health, _game.MaxHealth, new Color("44c698"));
        _energyText = Type($"能量   {b.Energy} / 100", 74, 134, 174, 36, 18, new Color("a4daff"));
        _energyBar = Gauge(241, 149, 124, 8, b.Energy, 100, new Color("4d9ac9"));
        _streak = Type($"连击 {b.Combo}", 373, 135, 94, 34, 17, Amber, H.Right);
        var active = _game.Effects;
        var badges = new List<string>();
        void Status(string label, int n)
        {
            if (n > 0) badges.Add($"{label} {n}");
        }
        Status("中毒", b.Poison);
        Status("眩晕", active.Stun);
        Status("怒吼", active.Cry);
        Status("觉醒", active.Awake);
        Status("鼓舞", active.Rally);
        Status("护盾", _game.Team.Shield);
        Status("祝福", _game.G.Blessings);
        if (badges.Count > 0)
        {
            float size = Math.Min(531, 33 + badges.Count * 83);
            Box(48, 205, size, 43);
            Center(string.Join("  ", badges), 48, 205, size, 43, badges.Count == 7 ? 14 : 16, Lilac);
        }

        Box(945, 37, 448, 157, .91f);
        Type(foe.Name, 971, 52, 225, 44, foe.Name.Length >= 8 ? 22 : 27, Cream, H.Left, true);
        _foeText = Type($"生命  {b.Health} / {foe.Hp}", 1191, 57, 175, 39, 20, Coral, H.Right);
        _foeBar = Gauge(972, 106, 394, 14, b.Health, foe.Hp, new Color("e2725b"));
        var signal = b.Intent == Intent.Prepare ? "下回合重击" : b.Power == 0 ? "无直接伤害" :
            $"{(pair ? "前排" : "预计")} {_game.Incoming(false)} 点伤害";
        Type("意图    " + _game.Telegraph, 971, 131, 218, 41, 19, Amber);
        Type(signal, 1172, 131, 195, 41, 18, Coral, H.Right);

        Center($"{_game.Area.Name}    /    {_game.PhaseName}", 505, 39, 430, 40, 21, Cream, true);
        Divider(608, 89, 224);
        Center($"第 {_game.Round} 回合", 522, 97, 396, 52, 33, Cream, true);
        Btn("Inspect", "情报", 1269, 269, 124, 47, () => Dossier(foe, Combat), false, 17, true, Key.I);
        if (active.Bleed + active.Shatter > 0)
        {
            Box(846, 205, 203, 43);
            Center($"流血 {active.Bleed}    破甲 {active.Shatter}", 846, 205, 203, 43, 17, Coral);
        }
        Btn("Pause", "菜单", 1269, 209, 124, 47, () => Options(true), false, 17, true, Key.Escape);
        Box(46, 594, 1348, 179, .95f);
        Type("战  况", 79, 608, 90, 40, 22, Amber, H.Left, true);
        string narration = b.Log.Length == 0 ? foe.Story.Replace("\n\n", " ").Replace('\n', ' ') : b.Log;
        if (narration.Length > 58) narration = narration[..55] + "…";
        _feed = Type(narration, 186, 610, 1179, 37, 19, Cream);
        Line(79, 658, 1282);
        int low = _game.StrikePreview(0), high = _game.StrikePreview(5);
        string skill = Hero.Level < 2 ? "等级 2 解锁" : b.Cooldown > 0 ? "冷却一回合" : $"消耗 {_data.EnergyCost} 能量";
        void Command(Move move, string name, string icon, string desc, int i, Key key) =>
            Inlay(move.ToString(), name, 79 + 259 * i, 674, 245, 80, icon, desc, () => TakeTurn(move),
                i == 0, _game.Can(move), key, (i + 1).ToString());
        if (active.Stun > 0) Command(Move.Recover, "恢复行动", "shield", "眩晕  ·  跳过一回合", 0, Key.Key1);
        else Command(Move.Strike, "挥剑", "strike", $"伤害 {low} - {high}", 0, Key.Key1);
        string guard = pair ? $"本回合防御 +{_game.GuardBonus}" :
            _game.TargetKey == "hero" ? $"预计承伤 {_game.Incoming(true)}" : "当前目标为同伴";
        Command(Move.Guard, _game.GuardName, "shield", guard, 1, Key.Key2);
        Command(Move.Potion, "治疗药水", "potion", $"恢复 {_game.PotionHeal}  ·  剩 {Hero.Potions}", 2, Key.Key3);
        if (Hero.Level < 3) Command(Move.Skill, "强力一击", "skill", skill, 3, Key.Key4);
        else Inlay("Arts", "战斗技能", 856, 674, 245, 80, "skill", $"可用 {_game.Arts.Count(a => _game.Can(a.Move))} 招",
                Techniques, false, active.Stun == 0, Key.Key4, "4");
        Command(Move.Escape, "撤退", "flee", _game.EscapePercent == 0 ? "首领战不可撤退" : $"成功率 {_game.EscapePercent}%", 4, Key.Key5);
    }

    private void Techniques()
    {
        Modal("Arts", 1100, 640);
        Type("战斗技能", 230, 128, 356, 53, 34, Cream, H.Left, true);
        Type($"攻击 {_game.AttackNow}      敌防御 {_game.EnemyDefense}       能量 {_game.Battle.Energy} / 100",
            620, 134, 579, 44, 21, Mint, H.Right);
        Line(232, 201, 974);
        Key[] keys = [Key.Key1, Key.Key2, Key.Key3, Key.Key4, Key.Key5, Key.Key6, Key.Key7, Key.Key8, Key.Key9];
        var arts = _game.Arts;
        for (int i = 0; i < arts.Length; i++)
        {
            var art = arts[i];
            var state = _game.SkillState(art);
            bool enabled = state == "";
            var button = Btn(art.Move.ToString(), "", 228 + i % 3 * 334, 228 + i / 3 * 123, 316, 108,
                () => { Combat(); TakeTurn(art.Move); }, enabled, 20, enabled, keys[i]);
            var inside = Surface(button, 0, 0, 316, 108);
            Type($"{i + 1}   {art.Name}", 17, 10, 193, 44, 22, enabled ? Cream : Fog, H.Left, true, false, inside);
            Type(enabled ? $"{_game.Cost(art.Move)} 能量" : state, 174, 13, 124, 38, 16,
                enabled ? Mint : Amber, H.Right, false, false, inside);
            Type(art.Description, 17, 56, 286, 37, 16, enabled ? Cream : Fog, H.Left, false, false, inside);
        }
        Type("使用技能后进入冷却，传说一击每场限一次。", 230, 625, 483, 51, 18, Fog);
        Btn("Passives", "战斗被动", 723, 619, 218, 58, () => Passives(Techniques), false, 19, true, Key.P);
        Btn("Back", "返回战斗", 964, 619, 244, 58, Combat, false, 20, true, Key.Escape);
    }

    private static void Meter(ColorRect bar, Label label, string name, int value, int max, int width)
    {
        label.Text = $"{name}  {value} / {max}";
        bar.CreateTween().TweenProperty(bar, "size:x", (float)width * value / max, .12);
    }

    private async void TakeTurn(Move move, string ally = "", bool rear = false)
    {
        _locked = true;
        foreach (var b in _buttons.Values) b.Disabled = true;
        var encounter = _game.Battle;
        string enemyAction = _game.Telegraph;
        int initialHp = Hero.Health, capacity = _game.MaxHealth, enemyCapacity = _game.Foe.Hp;
        var turn = move == Move.Assist ? _game.Assist(ally, rear) : _game.Act(move);
        if (!Commit()) return;
        void StrikeLanded()
        {
            _feed.Text = turn.ActionText;
            Meter(_foeBar, _foeText, "生命", encounter.Health, enemyCapacity, 394);
            Meter(_energyBar, _energyText, "能量", turn.EnergyAfterMove, 100, 124);
            _streak.Text = $"连击 {encounter.Combo}";
        }
        void ResponseLanded()
        {
            _feed.Text = turn.Summary;
            int remaining = Hero.Report?.Outcome == Outcome.Defeat ? 0 : Hero.Health;
            Meter(_hpBar, _hpText, "生命", remaining, capacity, 394);
            Meter(_energyBar, _energyText, "能量", encounter.Energy, 100, 124);
        }
        Control Defender(string id)
        {
            if (id == "hero") return _player;
            if (id != _wingId)
            {
                _wing.Hide();
                SetWing(id);
            }
            return _wing;
        }
        if (!_still)
        {
            if (move == Move.Assist)
            {
                Play("Cut");
                Pop(613, _game.Member(ally).Skill, Amber);
                await Clash(true, rear ? turn.Splash : turn.Damage, false, true, StrikeLanded, _wing,
                    rear ? _reserve : _opponent);
                if (turn.Heal > 0)
                {
                    Pop(PlayerX, $"+{turn.Heal}", Mint);
                    Meter(_hpBar, _hpText, "生命", initialHp + turn.Heal, capacity, 394);
                }
            }
            else if (move is Move.Strike or Move.Skill or Move.Wheel or Move.Vital or Move.Legend or Move.Break or Move.Counter)
            {
                Play("Cut");
                await Clash(true, turn.Damage, turn.Critical, move != Move.Strike, StrikeLanded, _player, _opponent);
            }
            else
            {
                var sign = move switch
                {
                    Move.Guard => $"防御 +{_game.GuardBonus}", Move.Potion => $"+{turn.Heal}",
                    Move.Cry => $"怒吼 +{turn.Heal}", Move.Awaken => "龙之觉醒", Move.Rally => "鼓舞", Move.Recover => "恢复行动",
                    Move.Escape => turn.Countered || turn.Poison > 0 ? "撤退失败" : "脱离战斗",
                    _ => throw new ArgumentOutOfRangeException(nameof(move))
                };
                _feed.Text = turn.ActionText;
                Meter(_energyBar, _energyText, "能量", turn.EnergyAfterMove, 100, 124);
                if (turn.Heal != 0) Meter(_hpBar, _hpText, "生命", initialHp + turn.Heal, capacity, 394);
                Pop(PlayerX, sign, move == Move.Guard ? Amber : Mint);
                await WaitFor(.37);
            }
            if (!rear && turn.Splash > 0) Pop(_reserve.Position.X, $"-{turn.Splash}", Coral);
            if (turn.Poison != 0)
            {
                Pop(PlayerX - 100, $"中毒 -{turn.Poison}", Lilac);
                Meter(_hpBar, _hpText, "生命", Math.Max(0, initialHp + turn.Heal - turn.Poison), capacity, 394);
                await WaitFor(.23);
            }
            if (turn.Countered)
            {
                if (turn.Received == 0 && !turn.Dodged)
                {
                    Pop(FoeX, enemyAction, Amber);
                    _feed.Text = turn.Summary;
                }
                else
                {
                    await Clash(false, turn.Received, turn.Response == Intent.Critical,
                        turn.Response is Intent.Heavy or Intent.Roar or Intent.Frenzy or Intent.Special, ResponseLanded,
                        _opponent, Defender(turn.Target));
                }
            }
            else if (encounter.Health == 0)
                _opponent.CreateTween().TweenProperty(_opponent, "modulate:a", 0, .30);
            if (turn.Support is { } support)
            {
                if (support.Damage == 0 && !support.Dodged)
                {
                    Pop(PlayerX, "护盾吸收", Mint);
                    ResponseLanded();
                }
                else
                {
                    if (!support.Dodged) Pop(_reserve.Position.X, support.Action, Amber);
                    await Clash(false, support.Damage, false, false, ResponseLanded, _reserve, Defender(support.Target));
                }
            }
            await WaitFor(.37);
        }
        else Play("Impact");
        if (Hero.Report is { Outcome: Outcome.Victory }) Play("Treasure");
        _locked = false;
        ShowStage();
    }

    private async Task Clash(bool player, int damage, bool critical, bool powerful, Action onImpact, Control actor, Control target)
    {
        float sign = player ? 1 : -1;
        float start = actor.Position.X, end = target.Position.X;
        var dash = actor.CreateTween();
        dash.TweenProperty(actor, "position:x", start - sign * 21, .066);
        dash.TweenProperty(actor, "position:x", end - sign * 207, .142).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        await ToSignal(dash, Tween.SignalName.Finished);
        onImpact();
        if (damage > 0)
        {
            Play("Impact");
            var flare = new HitFlash { Position = new(end - sign * 48, target.Position.Y - 125), LeftToRight = player, Heavy = powerful || critical };
            _page.AddChild(flare);
            target.Modulate = new Color(1.55f, .48f, .38f);
            target.CreateTween().TweenProperty(target, "modulate", Colors.White, .23);
        }
        var recoil = target.CreateTween();
        recoil.TweenProperty(target, "position:x", end + sign * (damage == 0 ? 67 : 27), .075);
        recoil.TweenProperty(target, "position:x", end, .15).SetTrans(Tween.TransitionType.Sine);
        Pop(end, damage == 0 ? "闪避" : critical ? $"暴击  -{damage}" : $"-{damage}",
            damage == 0 ? Cream : critical ? Amber : player ? new Color("fff4ce") : Coral);
        var retreat = actor.CreateTween();
        retreat.TweenInterval(.07);
        retreat.TweenProperty(actor, "position:x", start, .20).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        await ToSignal(retreat, Tween.SignalName.Finished);
    }

    private void Pop(float x, string text, Color ink)
    {
        var number = Center(text, x - 152, 257, 304, 79, 43, ink, true);
        number.LabelSettings.OutlineSize = 8;
        number.LabelSettings.OutlineColor = new Color("192435");
        var motion = number.CreateTween();
        motion.TweenProperty(number, "position:y", 192, .48).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        motion.Parallel().TweenProperty(number, "modulate:a", 0, .23).SetDelay(.38);
        motion.TweenCallback(Callable.From(number.QueueFree));
    }

    private async Task WaitFor(double seconds) =>
        await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);

    private void Settlement()
    {
        var r = Hero.Report!;
        var foe = _data.Foes[r.Monster];
        bool victory = r.Outcome == Outcome.Victory;
        bool loss = r.Outcome == Outcome.Defeat;
        _backdrop = _game.Area.Art;
        Modal("Report", 824, 641);
        Emblem(720, 162, 92);
        Center(victory ? "战斗胜利" : loss ? "力竭倒下" : "安全撤退", 374, 215, 692, 75, 48, victory ? Amber : Cream, true);
        string opponent = victory && _game.Effects.Fallen.Count > 1 ? $"{foe.Name} 等 {_game.Effects.Fallen.Count} 个敌人" : foe.Name;
        Center($"{_game.Area.Name}    /    {opponent}    /    {r.Rounds} 回合", 377, 298, 686, 45, 21, Fog);
        Divider(450, 358, 540);
        if (victory)
        {
            Center($"经验   +{r.Experience}", 355, 385, 253, 53, 26, Mint, true);
            Center($"金币   +{r.Gold}", 591, 385, 258, 53, 26, Amber, true);
            Center(r.Potions == 1 ? "药水   +1" : $"剩余生命   {Hero.Health}", 838, 385, 250, 53, 24, Cream, true);
            bool capped = Hero.Level == _data.Levels.Length;
            string progress = capped ? "已满级" : $"{Hero.Experience} / {_game.Rank.Experience}";
            Center($"Lv. {Hero.Level}    {_game.Title}       {progress}", 368, 461, 704, 39, 21, Cream);
            Gauge(464, 518, 512, 11, capped ? _game.Rank.Experience : Hero.Experience, _game.Rank.Experience, new Color("d1a258"));
            string message = r.NewLevel switch
            {
                2 => "升至 2 级！生命回满，习得「强力一击」。",
                > 2 => $"升至 {r.NewLevel} 级！生命已回满。",
                _ => r.LastMove
            };
            Type(message, 354, 549, 732, 59, message.Length > 34 ? 17 : 21, r.NewLevel > 0 ? Amber : Fog, H.Center, false, true);
        }
        else
        {
            Center(loss ? $"遗失 {Math.Abs(r.Gold)} 枚金币，生命已恢复。" : "这次没有取得战利品。", 359, 403, 722, 54, 25, loss ? Coral : Mint, true);
            Center(loss ? "你在女神像下醒来。补充装备后再试一次吧。" : "你沿原路返回，避开了追兵。", 360, 480, 720, 57, 21, Cream);
        }
        Btn("Return", victory ? "继续旅程" : "返回" + _game.Town.Name, 540, 617, 360, 65, () => Advance(_game.ReturnHome), true, 23, true, Key.Space, Key.Enter);
    }
}
