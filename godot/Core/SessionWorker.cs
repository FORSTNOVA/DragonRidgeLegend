using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading.Tasks;

namespace DragonRidge;

// One private channel per stateful library or package of HTML pages. Only
// the embedded entry point receives the pipe name. No TCP port or shared
// profile is required. Requests follow the game's serial event ordering.
internal sealed class SessionWorker : IDisposable
{
    private readonly string _name="drl-"+Guid.NewGuid().ToString("N");
    private readonly NamedPipeServerStream _pipe;
    private Process? _process;
    private DirectoryInfo? _profile;
    private readonly List<FileStream> _files=[];
    private bool _failed;

    private FileStream CreateFile(string name)
    {
        string path=Path.Combine(_profile!.FullName,name);
        var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read);
        _files.Add(stream);
        return stream;
    }

    private string Create(string name,byte[] bytes)
    {
        var stream=CreateFile(name);
        stream.Write(bytes);
        stream.Flush();
        return stream.Name;
    }

    internal SessionWorker()
    {
        _pipe=new NamedPipeServerStream(_name,PipeDirection.InOut,1,PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
    }

    internal void Start(string host,string file,WindowResources? pages,bool debugMode,bool isPackaged)
    {
        string channel=@"\\.\pipe\"+_name;
        var start=new ProcessStartInfo
        {
            FileName=host, WorkingDirectory=Path.GetDirectoryName(host)!,
            UseShellExecute=false, CreateNoWindow=true, RedirectStandardError=true
        };
        if (pages!=null)
        {
            _profile=Directory.CreateTempSubdirectory("DragonRidge-");
            string main=Create("main.cjs",Encoding.UTF8.GetBytes(ElectronWorker.Wire+"\n"+ElectronWorker.ReadBridge("WindowHost")));
            Create("preload.cjs",Encoding.UTF8.GetBytes(ElectronWorker.ReadBridge("Preload")));
            Create("resources.json",pages.Snapshot(debugMode,isPackaged,CreateFile));
            start.Environment.Remove("NODE_OPTIONS");
            start.Environment.Remove("NODE_PATH");
            start.Environment.Remove("ELECTRON_RUN_AS_NODE");
            start.Environment.Remove("ELECTRON_NO_ASAR");
            start.Environment["DRL_WINDOW_CHANNEL"]=channel;
            start.ArgumentList.Add("--user-data-dir="+_profile.FullName);
            start.ArgumentList.Add(main);
        }
        else ElectronWorker.Configure(start,file,"session",channel,[]);
        _process=Process.Start(start) ?? throw new InvalidDataException($"Cannot start {host}.");
        _process.ErrorDataReceived+=(_,line)=>{
            if (line.Data is string detail)
                lock (_messages)
                    if (_messages.Length<4096) _messages.AppendLine(detail);
        };
        _process.BeginErrorReadLine();
        try
        {
            Connect(_process).WaitAsync(TimeSpan.FromSeconds(6)).GetAwaiter().GetResult();
        }
        catch (Exception error) when (error is IOException or InvalidDataException or TimeoutException)
        {
            _failed=true;
            throw new InvalidDataException($"Electron session failed to start: {error.Message} {Diagnostics()}",error);
        }
    }

    private readonly StringBuilder _messages=new();
    private string Diagnostics()
    {
        lock (_messages) return _messages.ToString().Trim();
    }

    private async Task Connect(Process process)
    {
        var connected=_pipe.WaitForConnectionAsync();
        var exited=process.WaitForExitAsync();
        if (await Task.WhenAny(connected,exited).ConfigureAwait(false)==exited)
        {
            await exited.ConfigureAwait(false);
            throw new InvalidDataException($"Host exited 0x{process.ExitCode:X8} before connecting.");
        }
        await connected.ConfigureAwait(false);
        byte[] banner=await ReadLine().ConfigureAwait(false);
        if (!banner.AsSpan().SequenceEqual("ready"u8)) throw new InvalidDataException("Invalid Electron session handshake.");
    }

    private async Task<byte[]> ReadLine()
    {
        byte[] buffer=new byte[65538];
        int used=0;
        while (used<buffer.Length)
        {
            int read=await _pipe.ReadAsync(buffer.AsMemory(used)).ConfigureAwait(false);
            if (read==0) throw new EndOfStreamException("Electron session disconnected.");
            used+=read;
            if (buffer[used-1]=='\n') return buffer[..(used-1)];
        }
        throw new InvalidDataException("Electron session response exceeds 64 KiB.");
    }

    private async Task<byte[]> Request(string input)
    {
        await _pipe.WriteAsync(Encoding.UTF8.GetBytes(input+"\n")).ConfigureAwait(false);
        return await ReadLine().ConfigureAwait(false);
    }

    internal byte[] Exchange(string input)
    {
        if (_failed || _process!.HasExited)
            throw new InvalidDataException($"Electron session ended. Restart the game. {Diagnostics()}");
        byte[] response;
        try
        {
            response=Request(input).WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();
        }
        catch (Exception error) when (error is IOException or TimeoutException or InvalidDataException)
        {
            _failed=true;
            if (!_process.HasExited) _process.Kill(entireProcessTree:true);
            throw new InvalidDataException($"Electron session {error.GetType().Name}: {error.Message} {Diagnostics()}",error);
        }
        if (response.Length<2) throw new InvalidDataException("Empty Electron reply.");
        if (response[0]=='-') throw new InvalidDataException(Encoding.UTF8.GetString(response,1,response.Length-1));
        if (response[0]!='+') throw new InvalidDataException("Invalid Electron reply.");
        return response[1..];
    }

    public void Dispose()
    {
        _pipe.Dispose();
        try
        {
            if (_process is not null && !_process.WaitForExit(1500))
            {
                _process.Kill(entireProcessTree:true);
                _process.WaitForExit();
            }
        }
        finally
        {
            _process?.Dispose();
            foreach (var file in _files) file.Dispose();
            _profile?.Delete(recursive:true);
        }
    }
}
