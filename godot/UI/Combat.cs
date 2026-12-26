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
    private readonly List<Control> _guards = [];
    private string _wingId = "";

    private void Combat()
    {
        string target = _game.TargetKey;
        CombatView(target == "hero" ? "" : target);
    }

    // Feet set the row position. Anchor impact effects to the actual scaled
    // sprite so a small guard and a full-height boss both take a centred hit.
    private Control Actor(string atlas, int frame, float x, float feet, float width, float height)
    {
        var anchor = Surface(_page,x,feet,1,1);
        var sprite = Fighter(anchor,atlas,frame,0,0,width,height);
        anchor.PivotOffset = sprite.GetRect().GetCenter();
        return anchor;
    }

    private static Vector2 Focus(Control actor) => actor.Position + actor.PivotOffset;
    private static float ImpactScale(Control actor) => Math.Clamp(-actor.PivotOffset.Y / 125f,.55f,1f);

    private void SetWing(string id)
    {
        _wingId = id;
        bool forward = !_game.HeroFront;
        _wing = Actor("Allies",_game.Member(id).Frame,forward ? 517 : 349,forward ? Ground : 507,
            forward ? 294 : 214,forward ? 280 : 212);
    }

    private void CombatView(string acting)
    {
        Refresh("Battle", _game.BattleArt, .73f, .66f);
        BattleIntro();
        var b = _game.Battle;
        var foe = _game.Foe;
        bool party = _game.Team.Allies.Count != 0;
        bool pair = _game.HasRear && !_game.InFormation;
        _wingId = "";
        var live = _game.Team.Allies.Where(p => p.Value.Hp > 0).Select(p => p.Key).ToArray();
        if (live.Length > 0)
        {
            string partner = acting != "" ? acting : live.OrderByDescending(_game.InFront).First();
            if (_game.HeroFront) SetWing(partner);
            _player = Actor("Fighters",0,_game.HeroFront ? 512 : 347,_game.HeroFront ? Ground : 507,
                _game.HeroFront ? 284 : 210,_game.HeroFront ? 270 : 200);
            if (!_game.HeroFront) SetWing(partner);
        }
        else
        {
            _player = Actor("Fighters",0,party ? 460 : 383,Ground,362,345);
        }
        _guards.Clear();
        if (pair)
        {
            if (_game.Airborne)
            {
                int count = _game.Dragon.Guards.Count;
                for (int i = 0; i < count; i++)
                    AddGuard(_game.Rear, i, count);
                _reserve = _guards[0];
            }
            else
            {
                _reserve = Actor(MonsterArt(_game.Rear),_game.Rear.Frame,1194,507,200,205);
            }
            Box(1059,206,200,65,.91f);
            Center(_game.Airborne ? $"{_game.Rear.Name}  ×{_game.Dragon.Guards.Count}" : $"{_game.Rear.Name}  {_game.RearHealth}/{_game.Rear.Hp}", 1059, 208, 200, 30, 16, Amber);
            string pressure = _game.Airborne ? $"生命   {_game.EscortHealth}" :
                _game.Team.ReserveBleed > 0 ? $"后排追击  ·  {_game.AilmentName} {_game.Team.ReserveBleed}" : "存活时追加攻击";
            Center(pressure, 1059, 239, 200, 26, 15, Coral);
        }
        _rankActors.Clear();
        if (_game.InFormation) DrawFormation(_game.FormationViews());
        else
        {
            float width = foe.Key switch
            {
                "shadow_slime" => 266, "forest_boar" => 413, "goblin_scout" => 339, "fire_lizard" => 309,
                "netharion" => 462, _ => foe.Boss ? 424 : 375
            };
            _opponent = Actor(MonsterArt(foe),foe.Frame,_game.Airborne ? 1125 : pair ? 985 : 1058,
                _game.Airborne ? 515 : Ground,pair ? 302 : width,foe.Boss ? 354 : 325);
        }
        for (int i = _guards.Count - 1; i >= 0; i--) _guards[i].MoveToFront();
        int wound = _game.StartDamage;
        if (party) TeamBar(wound > 0 ? 26 : 0);

        Box(47, 37, 448, 157, .91f);
        Type($"{_data.Hero.Name}   Lv. {Hero.Level}", 73, 52, 223, 44, 28, Cream, H.Left, true);
        float health = (float)Hero.Health / _game.MaxHealth;
        Color healthTint = health < .15f ? Coral : health < .3f ? Amber : Mint;
        _hpText = Type($"生命  {Hero.Health} / {_game.MaxHealth}", 270, 57, 198, 39, 20, healthTint, H.Right);
        _hpBar = Gauge(74, 106, 394, 14, Hero.Health, _game.MaxHealth, health < .3f ? healthTint : new Color("44c698"));
        _energyText = Type($"能量   {b.Energy} / {_game.Rules.EnergyMax}", 74, 134, 174, 36, 18, new Color("a4daff"));
        _energyBar = Gauge(241, 149, 124, 8, b.Energy, _game.Rules.EnergyMax, new Color("4d9ac9"));
        _streak = Type($"连击 {b.Combo}", 373, 135, 94, 34, 17, Amber, H.Right);
        var active = _game.Effects;
        var badges = new List<string>();
        void Status(string label, int n)
        {
            if (n > 0) badges.Add($"{label} {n}");
        }
        if (health < .3f) badges.Add(health < .15f ? "生命垂危" : "生命偏低");
        Status("中毒", b.Poison);
        Status("灼烧", _game.Dragon.Burn);
        Status("侵蚀", _game.MarksOn("hero"));
        if (_game.Dragon.Afraid) badges.Add("恐惧");
        Status("眩晕", active.Stun);
        Status("怒吼", active.Cry);
        Status("觉醒", active.Awake);
        Status("鼓舞", active.Rally);
        Status("护盾", _game.Team.Shield);
        Status("祝福", _game.G.Blessings);
        if (badges.Count > 0)
        {
            bool wrap = badges.Count > 6;
            float size = Math.Min(448, 33 + badges.Count * 85);
            Box(48, 200, size, wrap ? 56 : 43);
            for (int i = 0; i < badges.Count; i += 6)
                Center(string.Join("  ", badges.Skip(i).Take(6)), 48, 200 + i/6*28, size, wrap ? 28 : 43, 16, Lilac);
        }

        Box(945, 37, 448, 157, .91f);
        Type(foe.Name, 971, 52, 225, 44, foe.Name.Length >= 8 ? 22 : 27, Cream, H.Left, true);
        _foeText = Type($"生命  {b.Health} / {foe.Hp}", 1191, 57, 175, 39, 20, Coral, H.Right);
        _foeBar = Gauge(972, 106, 394, 14, b.Health, foe.Hp, new Color("e2725b"));
        var signal = _game.Exhausted ? "防减半  ·  伤害 ×1.5" :
            b.Intent == Intent.Breath ? "攻击前排  ·  侵蚀" :
            b.Intent == Intent.Barrage ? "攻击后排  ·  穿甲" :
            b.Intent == Intent.Chaos ? "攻击全队  ·  恐惧" :
            b.Intent == Intent.Prepare ? "下回合重击" : b.Power == 0 ? "无直接伤害" :
            $"{(_game.CustomBoss || _game.HasSpecialGuide ? "预计" : _game.Airborne ? "魔龙" : _game.InFormation ? "首敌" : pair ? "前排" : "预计")} {_game.Incoming(false)} 点伤害";
        Type("意图    " + _game.Telegraph, 971, 131, 218, 41, 19, Amber);
        Type(signal, 1172, 131, 195, 41, 18, Coral, H.Right);

        Center($"{_game.BattlePlace}    /    {_game.PhaseName}", 505, 39, 430, 40, 21, Cream, true);
        Divider(608, 89, 224);
        Center($"第 {_game.Round} 回合", 522, 97, 396, 52, 33, Cream, true);
        if (_game.CustomBoss)
        {
            float meterX = active.Bleed + active.Shatter > 0 ? 511 : 558;
            Box(meterX, 196, 324, 46, .88f);
            Type("阶段", meterX + 12, 206, 70, 26, 17, Fog);
            Type($"{_game.BossPhaseNumber} / {_game.BossPlan.Phases.Length}", meterX + 84, 204, 56, 30, 19, Amber, H.Right, true);
            Type("护盾", meterX + 162, 206, 70, 26, 17, Fog);
            Type($"{_game.BossBarrier}", meterX + 236, 204, 72, 30, 19, _game.BossBarrier > 0 ? Lilac : Mint, H.Right, true);
        }
        if (wound > 0)
        {
            bool lethal = wound >= Hero.Health;
            Box(522, 150, 396, 38, .93f);
            string tick = $"行动前扣 {wound} 点生命";
            Center(lethal ? tick+"    ·    本次行动将中断" : tick, 522, 150, 396, 38, 18, lethal ? Coral : Lilac, true);
        }
        Btn("Inspect", "情报", 1269, 269, 124, 47, () => Dossier(foe, Combat), false, 17, true, Key.I);
        Btn("Intel", "战报  T", 1269, 329, 124, 47, () => Intel(), false, 17, true, Key.T);
        if (_game.CustomBoss)
            Btn("PatternGuide", "战术  B", 1269, 389, 124, 47, PatternGuide, false, 17, true, Key.B);
        else if (_game.HasSpecialGuide)
            Btn("SpecialGuide", "战术  B", 1269, 389, 124, 47, SpecialGuide, false, 17, true, Key.B);
        if (!_game.InFormation && active.Bleed + active.Shatter > 0)
        {
            Box(846, 205, 203, 43);
            Center($"{_game.AilmentName} {active.Bleed}    破甲 {active.Shatter}", 846, 205, 203, 43, 17, Coral);
        }
        Btn("Pause", "菜单", 1269, 209, 124, 47, () => Options(true), false, 17, true, Key.Escape);
        Box(46, 594, 1348, 179, .95f);
        Type("战  况", 79, 608, 90, 40, 22, Amber, H.Left, true);
        _feed = Type("", 186, 610, 1179, 37, 19, Cream);
        ShowFeed(b.Log.Length == 0 ? foe.Story : b.Log);
        Line(79, 658, 1282);
        int low = _game.StrikePreview(0), high = _game.StrikePreview(5);
        var first = _game.Describe(Move.Skill);
        string skill = _game.Can(Move.Skill) ? $"消耗 {_game.Cost(Move.Skill)} 能量" : _game.SkillState(first);
        void Command(Move move, string name, string icon, string desc, int i, Key key) =>
            Inlay(move.ToString(), name, 79 + 259 * i, 674, 245, 80, icon, desc, () => TakeTurn(move),
                i == 0, _game.Can(move), key, (i + 1).ToString());
        if (_game.MustRecover) Command(Move.Recover, "恢复行动", "shield", _game.Dragon.Afraid ?
            "恐惧  ·  跳过一回合" : "眩晕  ·  跳过一回合", 0, Key.Key1);
        else Command(Move.Strike, "挥剑", "strike", $"伤害 {low} - {high}", 0, Key.Key1);
        string guard = pair || _game.InFormation ? $"本回合防御 +{_game.GuardBonus}" :
            _game.TargetKey == "hero" ? $"预计承伤 {_game.Incoming(true)}" : "当前目标为同伴";
        Command(Move.Guard, _game.GuardName, "shield", guard, 1, Key.Key2);
        Command(Move.Potion, _data.Schedule.PotionName, "potion", $"恢复 {_game.PotionHeal}  ·  剩 {Hero.Potions}", 2, Key.Key3);
        if (!_game.ShowArts) Command(Move.Skill, first.Name, "skill", skill, 3, Key.Key4);
        else Inlay("Arts", "战斗技能", 856, 674, 245, 80, "skill", $"可用 {_game.Arts.Count(a => _game.Can(a.Move)) + _game.ModArts.Count(a => _game.ArtState(a)=="")} 招",
                Techniques, false, !_game.MustRecover, Key.Key4, "4");
        Command(Move.Escape, "撤退", "flee", _game.EscapePercent == 0 ? "首领战不可撤退" : $"成功率 {_game.EscapePercent}%", 4, Key.Key5);
    }

    private void ShowFeed(string message)
    {
        _feed.Text=Excerpt(message,58,55,1179,19);
        _feed.TooltipText=Localize(message);
        _feed.MouseFilter=MouseFilterEnum.Pass;
    }

    private void Techniques()
    {
        Modal("Arts", 1100, 640);
        Type("战斗技能", 230, 128, 180, 53, 34, Cream, H.Left, true);
        ArtButton();
        Type($"攻击 {_game.AttackNow}      敌防御 {_game.EnemyDefense}       能量 {_game.Battle.Energy} / {_game.Rules.EnergyMax}",
            620, 134, 579, 44, 21, Mint, H.Right);
        if (_game.ArtStatus.Length > 0)
        {
            Line(232, 190, 974);
            Type(_game.ArtStatus, 232, 194, 974, 28, 15, Amber);
        }
        else Line(232, 201, 974);
        Key[] keys = [Key.Key1, Key.Key2, Key.Key3, Key.Key4, Key.Key5, Key.Key6, Key.Key7, Key.Key8, Key.Key9];
        var arts = _game.Arts;
        for (int i = 0; i < arts.Length; i++)
        {
            var art = arts[i];
            var state = _game.SkillState(art);
            bool enabled = state == "";
            var button = Btn(art.Move.ToString(), "", 228 + i % 3 * 334, 228 + i / 3 * 123, 316, 108,
                () => { Combat(); TakeTurn(art.Move); }, enabled, 20, enabled, keys[i]);
            button.TooltipText = Localize(_game.SkillText(art.Move));
            var inside = Surface(button, 0, 0, 316, 108);
            Type($"{i + 1}   {art.Name}", 17, 10, 193, 44, 22, enabled ? Cream : Fog, H.Left, true, false, inside);
            Type(enabled ? $"{_game.Cost(art.Move)} 能量" : state, 174, 13, 124, 38, 16,
                enabled ? Mint : Amber, H.Right, false, false, inside);
            Type(art.Description, 17, 56, 286, 37, 16, enabled ? Cream : Fog, H.Left, false, false, inside);
        }
        if (_game.CanAimRear(Move.Legend, ""))
            Btn("LegendRear", _game.Describe(Move.Legend).Name + "  ·  全力贯穿后排", 228, 619, 464, 58,
                () => { Combat(); TakeTurn(Move.Legend, "", true); }, false, 19, _game.Can(Move.Legend), Key.R);
        else Type("悬停查看说明。远程战技可选择目标排。", 230, 625, 483, 51, 18, Fog);
        Btn("Passives", "战斗被动", 723, 619, 218, 58, () => Passives(Techniques), false, 19, true, Key.P);
        Btn("Back", "返回战斗", 964, 619, 244, 58, Combat, false, 20, true, Key.Escape);
    }

    private void Meter(ColorRect bar, Label label, string name, int value, int max, int width)
    {
        label.Text = $"{Localize(name)}  {value} / {max}";
        bar.CreateTween().TweenProperty(bar, "size:x", (float)width * value / max, .12);
    }

    private void AddGuard(Monster foe, int index, int count)
    {
        _guards.Add(Actor(MonsterArt(foe),foe.Frame,888 + index * 65 - (count - 1) * 32,
            558 - index * 42,183 - index * 18,170 - index * 16));
    }

    private void TakeTurn(Move move, string ally = "", bool rear = false)
    {
        if (move != Move.Legend && _game.CanAimRear(move, ally))
        {
            ReachView(move, ally, back => { Combat(); ChooseTarget(move, ally, back); }, Combat);
            return;
        }
        ChooseTarget(move, ally, rear);
    }

    private void ChooseTarget(Move move, string ally, bool rear)
    {
        void Select(int index)
        {
            CombatView(move == Move.Assist ? ally : "");
            ResolveTurn(move, ally, rear, index);
        }
        if (_game.InFormation && _game.FormationTargets(move, ally, rear) is { Length: > 1 } targets)
            FormationTargetView(move, ally, targets, Select, Combat);
        else if (_game.ChooseGuard(move, ally, rear)) TargetView(move, ally, Select, Combat);
        else ResolveTurn(move, ally, rear, 0);
    }

    private void DrawGraphic(FlareKind graphic, Vector2 focus, bool upgraded, float scale)
    {
        if (graphic is FlareKind.LastStand or FlareKind.Awakening or FlareKind.Legend)
        {
            Move art = graphic switch {
                FlareKind.LastStand => Move.Counter, FlareKind.Awakening => Move.Awaken,
                FlareKind.Legend => Move.Legend, _ => throw new ArgumentOutOfRangeException(nameof(graphic))
            };
            _page.AddChild(new CrestBurst { Art=art,Position=focus,Scale=Vector2.One*scale });
        }
        else Flare(graphic,focus,upgraded,scale);
    }

    private void Flare(FlareKind kind, Vector2 center, bool upgraded = false, float scale = 1)
    {
        _page.AddChild(new AbilityFlare { Kind=kind, Position=center, Upgraded=upgraded, Scale=Vector2.One*scale });
    }

    private async void ResolveTurn(Move move, string ally, bool rear, int guard)
    {
        _locked = true;
        foreach (var b in _buttons.Values) b.Disabled = true;
        var encounter = _game.Battle;
        var state = _game.Effects;
        var unit = _game.InFormation ? _game.FormationTargets(move, ally, rear)[guard] : null;
        string enemyAction = unit == null ? _game.Telegraph : unit.Action;
        int initialHp = Hero.Health, capacity = _game.MaxHealth, enemyCapacity = _game.Foe.Hp;
        bool upgraded = (move is Move.Skill or Move.Wheel or Move.Cry) && _game.Enhanced(move);
        var cue = _game.Presentation(move,ally);
        bool customSelf=move==Move.Custom && _game.Art(ally).Target=="self";
        string skillId = move == Move.Custom ? ally : _data.Skills.ContainsKey(move) ? _game.AtLevel(move).Key : "";
        var presentation = PresentationFor(move, skillId);
        string subtitle = presentation == null ? "" : move == Move.Custom ? _game.Art(ally).Name : _game.Describe(move).Name;
        bool hitReserve = _game.AimAtEscort(move, ally, rear);
        var attackerArt = unit == null ? _opponent : _rankActors[unit.Slot];
        var targetArt = unit != null ? attackerArt : hitReserve ? _game.Airborne ? _guards[guard] : _reserve : _opponent;
        var escorts = _game.Airborne ? _game.Dragon.Guards.ToArray() : [];
        var escortFoe = _game.Airborne ? _game.Rear : null;
        var foe = unit == null ? _game.Foe : unit.Foe;
        int blessings = _game.G.Blessings;
        var before = Progress();
        Exchange turn;
        try
        {
            turn = move switch
            {
                Move.Assist=>_game.Assist(ally,rear,guard),
                Move.Custom=>_game.Cast(ally,rear,guard),
                _=>_game.Act(move,rear,guard)
            };
        }
        catch (ScriptFault error)
        {
            ScriptProblem(error);
            return;
        }
        // Commit the per-battle playback record together with the turn.
        bool firstClip = presentation != null && !_still && !turn.Events.Interrupted &&
            state.ShownClips.Add(presentation.Key);
        if (!Commit()) return;
        void StrikeLanded()
        {
            ShowFeed(turn.ActionText);
            if (attackerArt == _opponent) Meter(_foeBar, _foeText, "生命", turn.Events.TargetHealth, enemyCapacity, 394);
            Meter(_energyBar, _energyText, "能量", turn.EnergyAfterMove, _game.Rules.EnergyMax, 124);
            _streak.Text = Localize($"连击 {encounter.Combo}");
            var focus = Focus(targetArt);
            float scale = ImpactScale(targetArt);
            if (cue is { Graphic:var graphic } && graphic!=FlareKind.Default)
                DrawGraphic(graphic,focus,upgraded,scale);
            else switch (move)
            {
                case Move.Custom:
                case Move.Skill: Flare(FlareKind.Power,focus,upgraded,scale); break;
                case Move.Wheel: Flare(FlareKind.Whirlwind,focus,upgraded,scale); break;
                case Move.Break: Flare(FlareKind.Break,focus,scale:scale); break;
                case Move.Vital: Flare(FlareKind.Vital,focus,scale:scale); break;
            }
        }
        void ResponseLanded()
        {
            ShowFeed(turn.Summary);
            int remaining = Hero.Report?.Outcome == Outcome.Defeat ? 0 : Hero.Health;
            Meter(_hpBar, _hpText, "生命", remaining, capacity, 394);
            Meter(_energyBar, _energyText, "能量", encounter.Energy, _game.Rules.EnergyMax, 124);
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
        if (turn.Poison > 0) Play("sfx_tick_poison");
        if (turn.Burn > 0) Play("sfx_tick_burn");
        initialHp = Math.Max(0, initialHp - turn.Poison - turn.Burn);
        if (!_still && turn.Poison + turn.Burn > 0)
        {
            if (turn.Poison > 0)
            {
                Pop(PlayerX - 100, $"中毒 -{turn.Poison}", Lilac);
                Flare(FlareKind.Poison,_player.Position + new Vector2(-28,-116));
            }
            if (turn.Burn > 0)
            {
                Pop(PlayerX + 36, $"灼烧 -{turn.Burn}", Coral);
                Flare(FlareKind.Burn,_player.Position + new Vector2(24,-98));
            }
            Meter(_hpBar, _hpText, "生命", initialHp, capacity, 394);
            await WaitFor(.28);
        }
        if (turn.Events.Interrupted)
        {
            ResponseLanded();
            if (!_still) await WaitFor(.48);
        }
        else if (!_still)
        {
            if (presentation != null)
            {
                Control focus = move == Move.Awaken ? _player : targetArt;
                if (firstClip) await ShowCinematic(move, presentation, subtitle);
                if (_closing) return;
                if (_data.Cinematics.ContainsKey(move) && cue is (null or { Graphic:FlareKind.Default }))
                    _page.AddChild(new CrestBurst { Art = move, Position = Focus(focus) });
                if (presentation.Freeze > 0) await WaitFor(presentation.Freeze / 1000d);
            }
            ActionSounds(turn,cue);
            if (move == Move.Assist)
            {
                Play("sfx_slash");
                Pop(613, _game.Member(ally).Skill, Amber);
                await Clash(true, hitReserve ? turn.Splash : turn.Damage, false, true, StrikeLanded, _wing,
                    targetArt);
                if (turn.Heal > 0)
                {
                    Pop(PlayerX, $"+{turn.Heal}", Mint);
                    Meter(_hpBar, _hpText, "生命", initialHp + turn.Heal, capacity, 394);
                }
            }
            else if (move==Move.Custom && !customSelf || move is Move.Strike or Move.Skill or Move.Wheel or Move.Vital or Move.Legend or Move.Break or Move.Counter)
            {
                if (move is Move.Vital or Move.Legend or Move.Break) Play("sfx_slash");
                await Clash(true, hitReserve ? turn.Splash : turn.Damage, turn.Critical, move != Move.Strike,
                    StrikeLanded, _player, targetArt);
                if (turn.Heal>0)
                {
                    Pop(PlayerX, $"+{turn.Heal}", Mint);
                    Meter(_hpBar,_hpText,"生命",initialHp+turn.Heal,capacity,394);
                }
            }
            else
            {
                var sign = move switch
                {
                    Move.Custom => _game.Art(ally).Name,
                    Move.Guard => $"防御 +{_game.GuardBonus}", Move.Potion => $"+{turn.Heal}",
                    Move.Cry => $"怒吼 +{turn.Heal}", Move.Awaken => _game.Describe(move).Name, Move.Rally => "鼓舞", Move.Recover => "恢复行动",
                    Move.Escape => Hero.Report is {Outcome: Outcome.Escape} ? "脱离战斗" : "撤退失败",
                    _ => throw new ArgumentOutOfRangeException(nameof(move))
                };
                ShowFeed(turn.ActionText);
                Meter(_energyBar, _energyText, "能量", turn.EnergyAfterMove, _game.Rules.EnergyMax, 124);
                if (turn.Heal != 0) Meter(_hpBar, _hpText, "生命", initialHp + turn.Heal, capacity, 394);
                var center = Focus(_player);
                if (cue is {Graphic:var graphic} && graphic!=FlareKind.Default)
                    DrawGraphic(graphic,center,upgraded,1);
                else switch (move)
                {
                    case Move.Custom: Flare(FlareKind.Blessing,center); break;
                    case Move.Guard: Flare(FlareKind.Guard,center); break;
                    case Move.Potion: Flare(FlareKind.Restore,center); break;
                    case Move.Cry: Flare(FlareKind.Cry,center,upgraded); break;
                    case Move.Rally: Flare(FlareKind.Rally,center); break;
                }
                Pop(PlayerX, sign, move == Move.Guard ? Amber : Mint);
                await WaitFor(.37);
            }
            if (!hitReserve && turn.Splash > 0) Pop(_reserve.Position.X, $"-{turn.Splash}", Coral);
            for (var hit = turn.Events.Hits; hit != null; hit = hit.Next)
            {
                var enemy = _rankActors[hit.Slot];
                if (hit.Damage > 0) Pop(enemy.Position.X, $"-{hit.Damage}", Coral);
                if (hit.Down && hit.Damage > 0) enemy.Hide();
            }
            ResponseSounds(turn,foe);
            if (turn.Countered)
            {
                if (turn.Victims > 1) Pop(706, $"{enemyAction}  ×{turn.Victims}", Coral);
                if (turn.Received == 0 && !turn.Dodged)
                {
                    Pop(attackerArt.Position.X, enemyAction, Amber);
                    ShowFeed(turn.Summary);
                }
                else
                {
                    await Clash(false, turn.Received, turn.Response == Intent.Critical,
                        turn.Response is Intent.Heavy or Intent.Roar or Intent.Frenzy or Intent.Special or Intent.Pattern, ResponseLanded,
                        attackerArt, Defender(turn.Target));
                }
            }
            else if (turn.Events.TargetHealth == 0)
                attackerArt.CreateTween().TweenProperty(attackerArt, "modulate:a", 0, .30);
            var acting = new HashSet<int>();
            for (var blow = turn.Support; blow != null; blow = blow.Next) acting.Add(blow.Slot);
            for (int i = 0; i < escorts.Length; i++)
                if (escorts[i].Health <= 0 && !acting.Contains(i)) _guards[i].Hide();
            // Slots identify actors across the exchange. A new summon takes
            // a free spot in the row, even when its slot is greater than two.
            int nextSpot = 0;
            for (var support = turn.Support; support != null; support = support.Next)
            {
                if (escortFoe != null && support.Slot == _guards.Count)
                {
                    while (nextSpot < escorts.Length && acting.Contains(nextSpot)) nextSpot++;
                    AddGuard(escortFoe, nextSpot++, Math.Max(escorts.Length, acting.Count));
                }
                Control attacker = unit != null ? _rankActors[support.Slot] : escortFoe == null ? _reserve : _guards[support.Slot];
                if (support.Damage == 0 && !support.Dodged)
                {
                    if (unit != null) Pop(attacker.Position.X, support.Action, Amber);
                    else Pop(PlayerX, "护盾吸收", Mint);
                    ResponseLanded();
                }
                else
                {
                    if (!support.Dodged) Pop(attacker.Position.X, support.Action, Amber);
                    await Clash(false, support.Damage, false, false, ResponseLanded, attacker, Defender(support.Target));
                }
                if (support.Slot < escorts.Length && escorts[support.Slot].Health <= 0) attacker.Hide();
            }
            await WaitFor(.37);
        }
        else
        {
            ActionSounds(turn,cue);
            for (var hit = turn.Events.Hits; hit != null; hit = hit.Next)
            {
                var enemy = _rankActors[hit.Slot];
                if (hit.Damage > 0) Pop(enemy.Position.X, $"-{hit.Damage}", Coral);
                if (hit.Down && hit.Damage > 0) enemy.Hide();
            }
            ResponseSounds(turn,foe);
            if (turn.Damage + turn.Splash + turn.Received > 0) Play("sfx_hit");
        }
        ProgressSounds(before);
        ResultSounds(turn,foe,blessings);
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
            Play("sfx_hit");
            var flare = new HitFlash { Position = Focus(target), Scale = Vector2.One * ImpactScale(target),
                LeftToRight = player, Heavy = powerful || critical };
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
        var number = Type(text, x - 152, 257, 304, 79, 43, ink, HorizontalAlignment.Center, true, outline:true);
        var motion = number.CreateTween();
        motion.TweenProperty(number, "position:y", 192, .48).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        motion.Parallel().TweenProperty(number, "modulate:a", 0, .23).SetDelay(.38);
        motion.TweenCallback(Callable.From(number.QueueFree));
    }

    private async Task WaitFor(double seconds)
    {
        using var timer = GetTree().CreateTimer(seconds);
        await ToSignal(timer, SceneTreeTimer.SignalName.Timeout);
    }

    private void Settlement()
    {
        var r = Hero.Report!;
        var foe = _data.Foes[r.Monster];
        bool victory = r.Outcome == Outcome.Victory;
        bool loss = r.Outcome == Outcome.Defeat;
        _backdrop = _game.BattleArt;
        Modal("Report", 824, 641);
        Emblem(720, 162, 92);
        Center(victory ? "战斗胜利" : loss ? "力竭倒下" : "安全撤退", 374, 215, 692, 75, 48, victory ? Amber : Cream, true);
        string opponent = victory && _game.Effects.Fallen.Count > 1 ? $"{foe.Name} 等 {_game.Effects.Fallen.Count} 个敌人" : foe.Name;
        Center($"{_game.BattlePlace}    /    {opponent}    /    {r.Rounds} 回合", 377, 298, 686, 45, 21, Fog);
        Divider(450, 358, 540);
        if (victory)
        {
            Center($"经验   +{r.Experience}", 355, 385, 253, 53, 26, Mint, true);
            Center($"金币   +{r.Gold}", 591, 385, 258, 53, 26, Amber, true);
            Center(r.Potions == 1 ? "药水   +1" : $"剩余生命   {Hero.Health}", 838, 385, 250, 53, 24, Cream, true);
            bool capped = Hero.Level == _game.LevelLimit;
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
            Center(loss ? $"失去 {Math.Abs(r.Gold)} 金币、装备与祝福。生命已恢复。" : "这次没有取得战利品。", 359, 403, 722, 54, 25, loss ? Coral : Mint, true);
            Center(loss ? "你在女神像下醒来。补充装备后再试一次吧。" : "你沿原路返回，避开了追兵。", 360, 480, 720, 57, 21, Cream);
        }
        Btn("Pause", "菜单  Esc", 340, 617, 176, 65, () => Options(true), false, 18, true, Key.Escape);
        Btn("Intel", "查看战报  T", 924, 617, 176, 65, () => Intel(), false, 18, true, Key.T);
        Btn("Return", victory ? "继续旅程" : "返回" + _game.Town.Name, 540, 617, 360, 65, () => Advance(_game.ReturnHome), true, 23, true, Key.Space, Key.Enter);
    }
}
