using Godot;
using System;
using System.IO;
using System.Linq;

namespace DragonRidge;

public partial class Main
{
    private Transfer _transfer = null!;
    private string _originalPath = "";
    private int _transferPage;

    private void SelectOriginal()
    {
        _locked = true;
        var picker = new FileDialog {
            Name = "OriginalFile", Title = Localize("选择原版存档 · Saves 下的 save.json 或浏览器导出文件"),
            Access = FileDialog.AccessEnum.Filesystem, FileMode = FileDialog.FileModeEnum.OpenFile,
            Filters = [Localize("*.json, *.json.bak ; 原版存档")], Exclusive = true
        };
        AddChild(picker);
        var saves = Path.Combine(OS.GetEnvironment("APPDATA"),"dragon-ridge-legend","Saves");
        if (Directory.Exists(saves)) picker.CurrentDir = saves;
        void Close()
        {
            picker.QueueFree();
            _locked = false;
        }
        picker.FileSelected += file => { Close(); PreviewOriginal(file); };
        picker.Canceled += Close;
        picker.PopupCenteredRatio(.82f);
    }

    private void PreviewOriginal(string file)
    {
        try
        {
            _originalPath = Path.GetFullPath(file);
            _transfer = OriginalSave.Open(_data,_originalPath);
        }
        catch (Exception error) when (SaveError(error))
        {
            GD.PushError($"DRL_IMPORT_FAIL {file}: {error}");
            Confirm("无法导入存档","没有写入任何进度。请检查文件和模组。\n"+Shorten(Localize(error.Message),English ? 88 : 32),
                "重新选择",SelectOriginal,()=>OpenCabinet(false),"返回");
            return;
        }
        TransferPage(0);
    }

    private static string Shorten(string text,int width) => text.Length<=width ? text : text[..(width-1)]+"…";

    private void TransferPage(int page)
    {
        _transferPage=page;
        var a=_transfer.Game;
        var state=a.S;
        string scope = _variant.Length==0 ? "正常旅程" : "模组旅程 "+_variant;
        string file = Path.GetFileName(_originalPath);
        if (file is "save.json" or "save.json.bak")
            file=Directory.GetParent(_originalPath)!.Name+" / "+file;
        string[] lines=[
            $"{a.Town.Name}    ·    Lv.{state.Level}    经验 {state.Experience}",
            $"第 {a.WeekNumber} 周    ·    行动 {state.Actions}    耐心 {a.G.Patience}",
            $"生命 {state.Health} / {a.MaxHealth}    ·    药水 {state.Potions}",
            $"金币 {state.Gold}    ·    击杀 {a.L.Kills}",
            $"同伴 {a.G.Lineup.Count}    ·    天赋 {a.G.Talents.Count}    考核 {a.G.Passed.Count}",
            $"龙契 {(a.Contact?"已缔结":"未缔结")}    ·    铭文 {a.L.Fragments} / 5",
            $"原版 {state.Original!.Minutes} 分钟    ·    成就 {state.Original.Awards.Length}"
        ];
        TransferView(Shorten(file,28),$"{_transfer.Source}  →  {scope}",lines,_transfer.Notes,page,
            Enumerable.Range(1,4).Select(InspectSlot).ToArray());
    }

    private void ConfirmOriginal(int slot)
    {
        string path=SlotPath(slot);
        void Back() => TransferPage(_transferPage);
        if (string.Equals(_originalPath,Path.GetFullPath(path),StringComparison.OrdinalIgnoreCase))
        {
            Confirm("请选择别的槽位","不能写入原版存档所在的文件。","重新选择",Back,Back);
            return;
        }
        string notice = System.IO.File.Exists(path) ? "原手动档将备份，自动档保持不变。" : "自动档与原版文件保持不变。";
        Confirm($"导入至 {slot} 号手动槽",$"{_transfer.Game.Town.Name}  ·  Lv.{_transfer.Game.S.Level}  ·  险境\n{notice}",
            "确认导入",() =>
            {
                try { _transfer.Game.Save(path,true); }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                {
                    FileProblem(path,error,Back);
                    return;
                }
                Play("sfx_ui_save");
                OpenCabinet(false);
            },Back);
    }
}
