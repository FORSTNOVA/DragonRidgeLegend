using Godot;
using System;
using System.Linq;

namespace DragonRidge;

public partial class Main
{
    private const int ListenRows = 8;
    private static readonly string[] ListenTabs = ["配乐","环境","音效","战技与警报","对话","连击"];
    private sealed record ListenItem(string Key, string Name, int Channel);
    private static ListenItem[] Group(string[] keys, int channel, params string[] names) =>
        keys.Select((key,i) => new ListenItem(key,names[i],channel)).ToArray();

    private static readonly ListenItem[][] Library = [
        Group(SoundCue.MusicKeys,1,
            "标题 · 龙脊传说","阿什福德村","磐石镇","辉石城","王都","低语森林","暗影洞窟","北矿山道",
            "辉石平原","古代遗迹","王都地下","龙脊峰","野外交锋","首领战","最终决战","剧情 · 牺牲",
            "剧情 · 揭示"),
        Group(SoundCue.AmbienceKeys,2,
            "阿什福德村 · 白昼","阿什福德村 · 雨","阿什福德村 · 夜","磐石镇 · 白昼","磐石镇 · 夜","辉石城 · 白昼","辉石城 · 夜","王都 · 白昼",
            "王都 · 夜","森林 · 白昼","森林 · 雨","森林 · 夜","城内","洞窟","矿洞","平原 · 白昼",
            "平原 · 雨","平原 · 夜","古代遗迹","地下","峰顶","女神殿"),
        Group(SoundCue.EffectKeys,0,
            "攻击暴击","攻击命中","攻击落空","战斗开场","祝福消退","格挡","首领倒下","击败首领",
            "营火","连击提示","连击中断提示","暴击","倒下","战败","防御","龙啸",
            "遭遇","敌人攻击","敌人暴击","敌人倒下","获得装备","错误","首次命中","逃脱",
            "逃跑失败","治疗","英雄之刃","受击","升级","魔力爆发","菜单","同伴加入",
            "主角倒下","主角受伤","使用药水","完成任务","稀有掉落","裂隙扩张","发现秘密","护盾破碎",
            "通用技能","习得技能","挥剑","龙族攻击","大地攻击","火焰攻击","特殊治疗","寒冰攻击",
            "雷电攻击","毒素攻击","暗影攻击","虚空攻击","施加流血","施加中毒","施加眩晕","石门",
            "拔剑","流血伤害","灼烧伤害","中毒伤害","开始旅程","远行","成就解锁","取消",
            "确认","获得金币","悬停","获得物品","读档","关闭菜单","打开菜单","存档",
            "切换标签","警告","胜利","发现区域"),
        Group([..SoundCue.ExtraKeys[..10], ..SoundCue.AlertKeys],0,
            "施加灼烧","获得增益","强力一击","旋风斩","战斗怒吼","绝地反击","龙气斩","龙息斩",
            "刀锋守护","黎明之刃","心跳","濒危警报"),
        Group(SoundCue.ExtraKeys[10..],0,
            "老者","成年男子","成年女子","少年","少女","暗影","龙族","神圣之声"),
        [..Enumerable.Range(1,13).Select(i => new ListenItem("combo_" + i,$"连击  ·  {i} 次",0)),
         ..Enumerable.Range(1,9).Select(i => new ListenItem("break_" + i,$"中断  ·  {i} 次",0))]
    ];
    private ColorRect? _outputLevel;
    private Label? _outputDb;
    private readonly AudioEffectCapture _meter = new() { BufferLength = .25f };
    private int _meterIndex;
    private void UpdateLevel()
    {
        int frames = _meter.GetFramesAvailable();
        if (frames >= AudioServer.GetMixRate()/20)
        {
            float peak = 0;
            foreach (var frame in _meter.GetBuffer(frames))
                peak = Math.Max(peak,Math.Max(Math.Abs(frame.X),Math.Abs(frame.Y)));
            float db = Mathf.LinearToDb(peak);
            _outputLevel!.Size = new Vector2(484*Math.Clamp((db+80)/80,0,1),14);
            _outputDb!.Text = db <= -80 ? Localize("低于 -80 dBFS") : $"{db:F1} dBFS";
        }
    }

    private bool _listenFromGame;
    private int _addonPage, _listenTab, _listenPage;
    private ListenItem[] ListenItems => Library[_listenTab];
    private ListenItem? _listened;
    private SoundCue _gameCue = null!;
    private (string View, string Art) _scene;

    private void BeginListening(bool fromGame, int page)
    {
        AudioServer.SetBusEffectEnabled(0,_meterIndex,true);
        _listenFromGame = fromGame;
        _addonPage = page;
        _gameCue = _cue;
        _listened = null;
        BrowseSounds(0,0);
        StopListening();
    }

    private void BrowseSounds(int tab, int page)
    {
        _listenTab = tab;
        _listenPage = page;
        ListeningView();
    }

    private void SilencePreview()
    {
        _meter.ClearBuffer();
        foreach (var effect in _sounds.Values) effect.Stop();
        _native.SilenceEffects();
        _duckTime = 0;
        _musicGain = _intensity = 1;
        SetNativeGain(1);
    }

    private void ListenTo(ListenItem item)
    {
        SilencePreview();
        _listened = item;
        PlayCue(new(item.Channel == 1 ? item.Key : "",item.Channel == 2 ? item.Key : ""),true);
        if (item.Channel == 0) Play(item.Key);
        ListeningView();
    }

    private void StopListening()
    {
        SilencePreview();
        PlayCue(new("",""), true);
    }

    private void EndListening()
    {
        SilencePreview();
        AudioServer.SetBusEffectEnabled(0,_meterIndex,false);
        PlayCue(_gameCue,true);
        TuneScene(_scene.View,_scene.Art);
        Addons(_listenFromGame,_addonPage);
    }
}
