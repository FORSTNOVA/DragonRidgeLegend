using Godot;
using System;

namespace DragonRidge;

public partial class Main
{
    // Filters belong to the native and external music/ambience tracks, never the
    // master bus. This keeps alerts, dialogue and button feedback clear.
    private sealed class FilterBus : IDisposable
    {
        public readonly int Index;
        public readonly AudioEffectLowPassFilter Space = new();
        public readonly AudioEffectLowPassFilter State = new();

        public FilterBus(string name)
        {
            Index = AudioServer.BusCount;
            AudioServer.AddBus();
            AudioServer.SetBusName(Index,name);
            AudioServer.AddBusEffect(Index,Space);
            AudioServer.AddBusEffect(Index,State);
        }

        public void Tune(float baseHz, float stateHz)
        {
            AudioServer.SetBusEffectEnabled(Index,0,baseHz>0);
            AudioServer.SetBusEffectEnabled(Index,1,stateHz>0);
            if (baseHz>0) Space.CutoffHz = baseHz;
            if (stateHz>0) State.CutoffHz = stateHz;
        }

        public void Dispose()
        {
            AudioServer.RemoveBus(Index);
            Space.Dispose();
            State.Dispose();
        }
    }

    private FilterBus _musicBus = null!, _airBus = null!;
    private float _intensity = 1, _wantedIntensity = 1;
    private double _pulseIn, _alarmIn, _alarmPeriod;

    private void ConnectBuses()
    {
        _meterIndex = AudioServer.GetBusEffectCount(0);
        AudioServer.AddBusEffect(0,_meter);
        AudioServer.SetBusEffectEnabled(0,_meterIndex,false);
        _musicBus = new FilterBus("RidgeMusic");
        _airBus = new FilterBus("RidgeAir");
        foreach (var track in _layers.Values)
            track.Player.Bus = track.Channel == 1 ? "RidgeMusic" : "RidgeAir";
    }

    private void TuneScene(string view, string art)
    {
        bool encounter = view == "Battle";
        bool inGame = view is not ("Title" or "Playback" or "Listening");
        float health = encounter ? (float)Hero.Health / _game.MaxHealth : 1;
        float mood = inGame ? Hero.Mood / 100f : 1;
        float shadows = inGame ? _game.G.Darkness / 150f : 0;
        bool boss = encounter && _game.Foe.Boss;
        _wantedIntensity = boss ? 1 + .3f * (1 - (float)_game.Battle.Health / _game.Foe.Hp) :
            health < .3f ? 1.1f : 1;
        _musicBus.Tune(mood < .3f ? 2000 : 0, health < .3f ? 600 + health * 600 : 0);
        float cutoff = view switch
        {
            "Listening" => 0,
            "Lodge" or "Armory" => 5000,
            "Chapel" or "Relics" or "Academy" or "Facility" => 3000,
            "Battle" => boss ? 1500 : 3000,
            _ => art switch
            {
                "Mine" or "Crypt" or "Cavern" => 1500,
                "Ruins" or "Shrine" or "Dream" => 1200,
                "Peak" => 800,
                _ => 15000
            }
        };
        _airBus.Tune(cutoff,shadows > .5f ? 1500 - (shadows - .5f)*2000 : 0);
    }

    private void StopAlerts(float health)
    {
        if (health >= .3f && _pulseIn > 0)
        {
            _pulseIn = 0;
            StopEffect("heartbeat");
        }
        if (health >= .15f && _alarmIn > 0)
        {
            _alarmPeriod = _alarmIn = 0;
            StopEffect("critical_alarm");
        }
    }

    private void BattleAlerts(double delta)
    {
        float health = (float)Hero.Health / _game.MaxHealth;
        if (health < .3f)
        {
            _pulseIn -= delta;
            if (_pulseIn <= 0)
            {
                Play("heartbeat");
                _pulseIn = .5 + Math.Max(.05, health) * 2.5;
            }
        }
        if (health < .15f)
        {
            if (_alarmPeriod == 0) _alarmPeriod = _alarmIn = 1 + Random.Shared.NextDouble() * .5;
            _alarmIn -= delta;
            if (_alarmIn <= 0)
            {
                Play("critical_alarm");
                _alarmIn = _alarmPeriod;
            }
        }
    }
}
