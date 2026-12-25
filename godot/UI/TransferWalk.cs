using Godot;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using File = System.IO.File;

namespace DragonRidge;

public partial class Main
{
    private async Task CheckTransfer(string fixture,string format)
    {
        string dir=Path.GetDirectoryName(_mainSave)!;
        string file=Path.Combine(dir,"原版 龙契.json");
        string input=File.ReadAllText(fixture);
        string record=format=="Electron" ? JsonNode.Parse(input)![2]!.ToJsonString() : input;
        File.WriteAllText(file,record);
        var previous=Adventure.Begin(_data,511);
        previous.Save(_mainSave);
        previous.ReadPage(true);
        previous.Save(SlotPath(1));
        string auto=File.ReadAllText(_mainSave), old=File.ReadAllText(SlotPath(1));
        await Frame();
        await Shortcut(Key.L,"Cabinet");
        await Capture("01-Cabinet");
        await Shortcut(Key.Tab,"Cabinet");
        Require(!_buttons.ContainsKey("Original"),"no import to trial save");
        await Shortcut(Key.Tab,"Cabinet");
        await Shortcut(Key.Tab,"Cabinet");
        async Task<FileDialog> Browse()
        {
            foreach (bool down in new[]{true,false})
            {
                using var input=new InputEventKey { Keycode=Key.I,Pressed=down };
                GetViewport().PushInput(input,true);
            }
            await Frame();
            var window=GetNode<FileDialog>("OriginalFile");
            Require(window.Visible && _locked,"file picker");
            if (English) Require(window.Title.StartsWith("Select the original") && window.Filters.Single().EndsWith("Original saves"),
                "file picker language");
            return window;
        }
        var cancel=await Browse();
        cancel.GetCancelButton().EmitSignal(BaseButton.SignalName.Pressed);
        await Frame();
        Require(!_locked && _view=="Cabinet","cancel file picker");
        var picker=await Browse();
        picker.CurrentPath=file.Replace('\\','/');
        await Frame();
        picker.GetOkButton().EmitSignal(BaseButton.SignalName.Pressed);
        await Frame();
        Require(!_locked && _view=="Transfer" && _transfer.Source==format && _transfer.Game.Contact && _transfer.Game.S.Level==13,"read selected file");
        Require(_page.FindChildren("*","Label",true,false).OfType<Label>().Any(l=>l.Text==Path.GetFileName(file)),
            "import must preserve the original filename");
        await Capture("02-Import");
        await Shortcut(Key.Right,"Transfer");
        Require(_transferPage==1,"preview notes");
        await Press("ImportPrev","Transfer");
        await Shortcut(Key.Key1,"Confirm");
        await Press("Cancel","Transfer");
        Require(!File.Exists(BookPath) && File.ReadAllText(SlotPath(1))==old,"cancel import");
        await Press("Import1","Confirm");
        await Press("Yes","Cabinet");
        Require(!File.Exists(BookPath) && File.ReadAllText(_mainSave)==auto && File.ReadAllText(file)==record &&
            File.ReadAllText(Directory.GetFiles(dir,"*.bak").Single())==old,"manual backup only");
        await Press("Load_1","Confirm");
        await Press("Yes","Village");
        Require(_game.Contact && _game.S.Original!.Minutes==111 && _game.G.Lineup.ContainsKey("elena") &&
            File.ReadAllText(_mainSave)==File.ReadAllText(SlotPath(1)) && _book.Kills==47 &&
            Directory.GetFiles(dir,"*.bak").Select(File.ReadAllText).Contains(auto),"resume imported save");
        if (format!="Electron") Require(_book.Earned.Contains("rich"),"web account missing after resume");
        await Capture("03-Resume");
        await Press("Explore","Map");
        GD.Print("DRL_IMPORT_PASS ",format,", picker, preview, cancel, backup, load, 47 kills, world");
    }
}
