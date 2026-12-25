using Godot;
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using File = System.IO.File;

namespace DragonRidge;

public partial class Main
{
    private sealed record SlotCard(int Number, string Label, string Summary, string Time, bool Exists, bool Ready);
    private string ModeTitle => _save == _partySave ? "同伴试玩" : _save == _trialSave ? "章节试玩" : "正常旅程";
    private string BookPath => Path.ChangeExtension(_save, "collection.json");
    private string SlotPath(int slot) => slot switch
    {
        0 => _save,
        >= 1 and <= 4 => Path.ChangeExtension(_save, $"slot{slot}.json"),
        _ => throw new ArgumentOutOfRangeException(nameof(slot))
    };
    private RecordBook _book = null!;
    private bool _preserve, _unsavedRecords;
    private System.Collections.Generic.HashSet<string> _shown = [];
    private Panel _badge = null!;
    private Label _badgeName = null!;
    private double _badgeTime;

    private void MakeBadge()
    {
        _badge = Put(this, new Panel { ZIndex = 100, Visible = false }, 474, 2, 492, 34);
        using var style = FantasySkin.Plate(true);
        _badge.AddThemeStyleboxOverride("panel", style);
        Type("成就解锁", 18, 0, 92, 34, 17, Amber, heading:true, parent:_badge);
        _badgeName = Type("", 116, 0, 260, 34, 18, Cream, HorizontalAlignment.Center, true, parent:_badge);
        Type("Esc → V", 386, 0, 88, 34, 15, Mint, HorizontalAlignment.Right, parent:_badge);
    }

    private void NotifyAwards()
    {
        var fresh = _data.Awards.Where(a => _book.Earned.Contains(a.Key) && !_shown.Contains(a.Key)).ToArray();
        _badgeName.Text = Localize(fresh.Length == 1 ? fresh[0].Name : $"{fresh[0].Name}  等 {fresh.Length} 项");
        _shown.UnionWith(_book.Earned);
        _badgeTime = 3.5;
        _badge.Modulate = Colors.White;
        _badge.Show();
        Play("sfx_ui_achievement");
    }
    private uint FreshSeed() => _smoke ? _testSeed : (uint)Random.Shared.NextInt64(0, 1L << 32);

    private void CycleCabinet(bool gallery)
    {
        _save = _save == _mainSave ? _trialSave : _save == _trialSave ? _partySave : _mainSave;
        if (gallery) OpenCollection(false);
        else OpenCabinet(false);
    }

    private void LaunchNew(bool classic) => StartJourney(Adventure.Begin(_data, FreshSeed(), classic), _mainSave);

    private void StartJourney(Adventure game, string destination)
    {
        _save = destination;
        if (!ReadCollection(TitleScreen)) return;
        _game = game;
        Play("sfx_title_start");
        _preserve = true;
        SaveAndShow();
    }

    private void Resume() => LoadJourney(0, TitleScreen);

    private void LoadJourney(int slot, Action back)
    {
        string path = SlotPath(slot);
        Adventure loaded;
        try { loaded = Adventure.Load(_data, path); }
        catch (Exception error) when (SaveError(error))
        {
            FileProblem(path, error, back);
            return;
        }
        if (!ReadCollection(back)) return;
        _game = loaded;
        _saveAge = 0;
        Play("sfx_ui_load");
        _preserve = slot != 0;
        if (_preserve) SaveAndShow();
        else if (Remember()) ShowStage();
    }

    private static bool SaveError(Exception error) =>
        error is InvalidDataException or JsonException or IOException or UnauthorizedAccessException;

    private void FileProblem(string path, Exception error, Action back)
    {
        Play("sfx_error");
        GD.PushError($"Cannot access {path}: {error}");
        Confirm("档案操作失败", $"请检查文件内容与读写权限。\n{Path.GetFileName(path)}", "打开目录", () =>
        {
            OS.ShellOpen(Path.GetDirectoryName(path)!);
            back();
        }, back, "返 回");
    }

    private bool ReadCollection(Action back)
    {
        try
        {
            _book = Path.Exists(BookPath) ? RecordBook.Load(BookPath, _data) : new RecordBook();
            _unsavedRecords = false;
            _shown = _book.Earned.ToHashSet();
            return true;
        }
        catch (Exception error) when (SaveError(error))
        {
            FileProblem(BookPath, error, back);
            return false;
        }
    }

    private bool Remember()
    {
        _unsavedRecords |= _book.Capture(_game);
        if (!_unsavedRecords) return true;
        try
        {
            _book.Save(BookPath);
            _unsavedRecords = false;
            if (_book.Earned.Count > _shown.Count) NotifyAwards();
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            GD.PushError($"Cannot save collection {BookPath}: {error}");
            _locked = false;
            Confirm("纪要写入失败", "本次成就与画廊尚未写入。\n请检查存档目录的写入权限和剩余空间。", "重新写入",
                () => { if (Remember()) ShowStage(); }, TitleScreen, "返回标题");
            return false;
        }
    }

    private double _saveAge;

    private void Autosave(double delta)
    {
        // A modal can represent a preview or an unconfirmed change. Only write
        // committed gameplay screens, and never the manual source slot.
        if (_locked || _view is not ("Story" or "Village" or "Battle" or "Report")) return;
        _saveAge += delta;
        if (_saveAge * 1000 >= _data.Extra.SaveMs) Commit();
    }

    private bool Commit()
    {
        try
        {
            _game.Save(_save, _preserve);
            _saveAge = 0;
            _preserve = false;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            GD.PushError($"Cannot save {_save}: {error}");
            _locked = false;
            Confirm("保存失败", "本次进度未写入。请检查磁盘空间和目录权限。\n返回标题会放弃刚才的操作。", "重新保存",
                SaveAndShow, TitleScreen, "返回标题");
            return false;
        }
        return Remember();
    }

    private void TakePrize(string key, int sheet) => VisitTown(() => _game.TakePrize(_book,key), () => PrizePage(sheet));

    private void OpenCollection(bool fromGame)
    {
        if (ReadCollection(() => Options(fromGame))) RecordsView(fromGame);
    }

    private void ReplayEnding(Ending ending, Action back)
    {
        var pages = _data.World.Scenes["end_" + ending.Key];
        ReadMemory(pages, 0, back);
    }

    private SlotCard InspectSlot(int slot)
    {
        string path = SlotPath(slot);
        if (!Path.Exists(path)) return new(slot, "尚未记录", "选择一个手动槽位保存旅程。", "", false, false);
        try
        {
            var game = Adventure.Load(_data, path);
            var s = game.S;
            string location = s.Stage switch
            {
                Stage.Battle => $"对战{game.Foe.Name} · 第 {game.Round} 回合",
                Stage.Report => "战斗结算", Stage.Choice => "深渊裂隙", Stage.Finale => game.Ending.Title,
                Stage.Opening => "黎明守夜", Stage.Forest => "低语森林", Stage.Growth => "成长的力量",
                Stage.Weekly => "旅途周报", Stage.Village => "城中休整", Stage.Answer => "艾琳娜的提问",
                Stage.Story or Stage.Crossroad => game.Scene.Title,
                _ => throw new InvalidDataException($"Unknown saved stage {s.Stage}.")
            };
            return new(slot, $"{(game.L.Classic ? "险境" : "旅途")} {game.L.Cycle}   ·   {game.Town.Name}   Lv.{s.Level}",
                $"第 {s.Week + 1} 周   ·   {location}   ·   胜利 {s.Wins} 场",
                File.GetLastWriteTime(path).ToString("yyyy-MM-dd HH:mm"), true, true);
        }
        catch (Exception error) when (SaveError(error))
        {
            GD.PushError($"Cannot inspect {path}: {error}");
            return new(slot, "无法读取这份存档", $"文件未被修改，请检查 {Path.GetFileName(path)}", "", true, false);
        }
    }

    private void OpenCabinet(bool fromGame) => CabinetView(fromGame, Enumerable.Range(0, 5).Select(InspectSlot).ToArray());

    private void WriteSlot(int slot)
    {
        string path = SlotPath(slot);
        void Back() => OpenCabinet(true);
        Confirm($"保存到 {slot} 号槽位", "手动记录当前进度。\n有旧存档时，原文件会移入备份。", "写入存档", () =>
        {
            try { _game.Save(path, true); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                FileProblem(path, error, Back);
                return;
            }
            Play("sfx_ui_save");
            Back();
        }, Back);
    }

    private void RestoreSlot(int slot, bool fromGame)
    {
        void Back() => OpenCabinet(fromGame);
        Confirm(slot == 0 ? "读取自动存档" : $"读取 {slot} 号槽位", slot == 0 ?
            $"继续{ModeTitle}的自动存档。" : "当前自动存档会移入备份。\n手动存档内容不会改变。", "读取存档",
            () => LoadJourney(slot, Back), Back);
    }

    private void EraseSlot(int slot, bool fromGame)
    {
        string path = SlotPath(slot);
        void Back() => OpenCabinet(fromGame);
        Confirm(slot == 0 ? "移走自动存档" : $"移走 {slot} 号存档", slot == 0 ?
            "自动存档将移至备份并返回标题。\n手动存档和纪要会保留。" :
            "这份存档将从列表移除。\n原文件会留在存档目录，扩展名为 .bak。", "移至备份", () =>
        {
            try { File.Move(path, Adventure.BackupName(path)); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                FileProblem(path, error, Back);
                return;
            }
            if (slot == 0) TitleScreen();
            else Back();
        }, Back);
    }

    private void ConfirmPlus() => Confirm("新的轮回", "重置人物、装备、同伴和剧情。保留成就与画廊。\n原自动档移至备份，手动档保持不变。", "再次出发",
        () => StartJourney(_game.NewPlus(FreshSeed()), _save), Finale);

    private void ConfirmCleanse() => Confirm("净化暗蚀", "女神之泪只能使用一次。\n抹去此刻的暗纹与黑暗值，保留往事。", "献出眼泪",
        () => VisitTown(_game.Cleanse, Chapel), Chapel);

    private void VisitDream() => Destination(_game.Zone("dream_realm"), Chapel);
}
