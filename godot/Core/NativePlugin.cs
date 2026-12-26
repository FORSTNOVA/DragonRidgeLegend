using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace DragonRidge;

public sealed record PluginIdentity(string Id,string Sha256)
{
    public bool IsPage => Id.EndsWith(".html",StringComparison.OrdinalIgnoreCase);
    public bool IsNode => Id.EndsWith(".node",StringComparison.OrdinalIgnoreCase);
}

public sealed class PluginApprovalRequired(PluginIdentity plugin)
    : IOException($"Native plugin requires approval for this launch: {plugin.Id} SHA-256 {plugin.Sha256}")
{
    public PluginIdentity Plugin { get; } = plugin;
}

// The executable is chosen by the application. Neither mod data nor saves
// can grant permissions or supply a command to run.
public sealed class NativeSession(string hostPath,bool debugMode=false,bool isPackaged=false) : IDisposable
{
    private readonly List<SessionWorker> _workers=[];
    private bool _closed;
    internal void EnsureOpen() => ObjectDisposedException.ThrowIf(_closed,this);

    internal SessionWorker Open(string host,string file,WindowResources? pages,List<string> setup)
    {
        var worker=new SessionWorker();
        bool ready=false;
        try
        {
            worker.Start(host,file,pages,debugMode,isPackaged);
            foreach (var message in setup) worker.Exchange(message);
            _workers.Add(worker);
            ready=true;
            return worker;
        }
        finally
        {
            if (!ready) worker.Dispose();
        }
    }

    public void Dispose()
    {
        _closed=true;
        _approved.Clear();
        List<Exception> errors=[];
        foreach (var worker in _workers)
        {
            try { worker.Dispose(); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or Win32Exception or InvalidOperationException)
            {
                errors.Add(error);
            }
        }
        _workers.Clear();
        if (errors.Count!=0) throw new AggregateException("Failed to close Electron sessions.",errors);
    }

    private readonly HashSet<PluginIdentity> _approved=[];
    public string ElectronPath { get; init; } = Path.Combine(Path.GetDirectoryName(hostPath)!,"Electron","electron.exe");

    public void Approve(PluginIdentity plugin)
    {
        EnsureOpen();
        _approved.Add(plugin);
    }

    internal string Host(PluginIdentity plugin)
    {
        EnsureOpen();
        if (!_approved.Contains(plugin)) throw new PluginApprovalRequired(plugin);
        if (!OperatingSystem.IsWindows() || RuntimeInformation.ProcessArchitecture!=Architecture.X64)
            throw new InvalidDataException($"Windows x64 required for {plugin.Id}.");
        bool electron=plugin.IsNode || plugin.IsPage;
        string path=electron ? ElectronPath : hostPath;
        if (!Path.IsPathFullyQualified(path) || !File.Exists(path))
        {
            string kind=electron ? "Electron runtime (install Electron/electron.exe or set DRL_ELECTRON)" : "native plugin host";
            throw new FileNotFoundException($"Missing {kind} for {plugin.Id}: {path}",path);
        }
        return path;
    }
}

internal sealed class NativePlugin(string root,PluginIdentity identity,string? importName,string[] callbacks,bool persistent,WindowResources? resources)
{
    internal PluginIdentity Identity => identity;
    internal string? ImportName => importName;
    internal bool Persistent => persistent;
    internal string Signature => (importName is null ? "" : importName+":") +
        (persistent ? "session:" : "") + (callbacks.Length==0 ? "" : string.Join(',',callbacks)+":") + identity.Sha256;
    private NativeSession _owner=null!;
    private SessionWorker? _worker;
    internal SessionWorker Worker => _worker!;
    private NativePlugin[] _pages=[];
    private string _host=null!;
    private const int MaxReply=65536;

    private static string Fingerprint(FileStream file)
    {
        if (file.Length is 0 or >32*1024*1024)
            throw new InvalidDataException($"Expected a native plugin of 1 byte to 32 MiB at {file.Name}.");
        return Convert.ToHexString(SHA256.HashData(file));
    }

    internal static NativePlugin Inspect(string root,string id,string path,string? importName,string[] callbacks,bool persistent,WindowResources? resources)
    {
        foreach (char ch in id)
            if (char.IsControl(ch) || char.GetUnicodeCategory(ch)==System.Globalization.UnicodeCategory.Format)
                throw new InvalidDataException("Control and formatting characters are prohibited in plugin paths.");
        using var file=File.OpenRead(path);
        var plugin=new PluginIdentity(id,Fingerprint(file));
        if (plugin.IsPage)
        {
            if (file.Length>65536) throw new InvalidDataException($"Window page exceeds 64 KiB: {id}.");
            file.Position=0;
            ReadPage(file);
        }
        return new(root,plugin,importName,callbacks,persistent,resources);
    }

    internal void Authorize(NativeSession? session)
    {
        if (session is null) throw new PluginApprovalRequired(identity);
        _host=session.Host(identity);
        _owner=session;
    }

    internal List<ScriptEntry> Run(string hook,Dictionary<string,object> context)
    {
        string input=hook=="load" ? "{}" : (string)context["json"];
        return ScriptEntry.Decode(Invoke("hook",hook,input));
    }

    internal JsonElement Exports(NativePlugin[] group)
    {
        if (identity.IsPage)
        {
            _pages=group;
            return JsonSerializer.SerializeToElement(new { callable=false,methods=new[]{"BrowserWindow"},values=new {} });
        }
        try
        {
            using var doc=JsonDocument.Parse(Invoke("describe","","{}"));
            return doc.RootElement.Clone();
        }
        catch (Exception error) when (error is JsonException or InvalidDataException)
        {
            throw new ScriptFault($"{identity.Id} / exports — {error.Message}",error);
        }
    }

    internal string Call(string method,string request)
    {
        try
        {
            using var doc=JsonDocument.Parse(Invoke("call",method,request));
            return doc.RootElement.GetRawText();
        }
        catch (Exception error) when (error is JsonException or InvalidDataException)
        {
            throw new InvalidDataException($"{identity.Id} / {method} — {error.Message}",error);
        }
    }

    private static byte[] ReadPage(FileStream file)
    {
        byte[] bytes=new byte[file.Length];
        file.ReadExactly(bytes);
        try
        {
            if (new UTF8Encoding(false,true).GetString(bytes).Contains('\0'))
                throw new InvalidDataException($"Unexpected null byte in {file.Name}.");
        }
        catch (DecoderFallbackException error)
        {
            throw new InvalidDataException($"Expected a UTF-8 window page in {file.Name}.",error);
        }
        return bytes;
    }

    private byte[] VerifiedPage()
    {
        var path=ExtensionFiles.Child(root,"Mods/"+identity.Id);
        using var file=File.OpenRead(path);
        if (Fingerprint(file)!=identity.Sha256) throw new InvalidDataException($"Window page changed after approval: {identity.Id}.");
        file.Position=0;
        return ReadPage(file);
    }

    private byte[] SessionCall(string path,string input)
    {
        if (_worker is null)
        {
            var setup=new List<string>();
            foreach (var page in _pages)
            {
                string name=page.Identity.Id.Split('/',3)[2];
                var message=new { op="page", name, html=Convert.ToBase64String(page.VerifiedPage()) };
                setup.Add(JsonSerializer.Serialize(message));
            }
            _worker=_owner.Open(_host,path,resources,setup);
        }
        return _worker.Exchange(input);
    }

    private byte[] Invoke(string operation,string member,string input)
    {
        _owner.EnsureOpen();
        if (Encoding.UTF8.GetByteCount(input)>131072)
            throw new InvalidDataException("Native plugin input exceeds 128 KiB.");
        try
        {
            string path=ExtensionFiles.Child(root,"Mods/"+identity.Id);
            // Deny writes and deletion while the helper loads this exact file.
            using var file=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read);
            if (Fingerprint(file)!=identity.Sha256)
                throw new InvalidDataException("Native plugin changed after approval. Restart and verify the new fingerprint.");
            if (persistent) return SessionCall(path,operation=="describe" ? """{"op":"describe"}""" : input);
            var start=new ProcessStartInfo
            {
                FileName=_host, UseShellExecute=false, CreateNoWindow=true,
                WorkingDirectory=Path.GetDirectoryName(_host)!,
                RedirectStandardInput=true, RedirectStandardOutput=true, RedirectStandardError=true
            };
            if (identity.IsNode) ElectronWorker.Configure(start,file.Name,operation,member,callbacks);
            else
            {
                start.ArgumentList.Add(file.Name);
                start.ArgumentList.Add(member);
            }
            using var worker=new Process { StartInfo=start };
            if (!worker.Start()) throw new InvalidDataException($"Cannot start {_host}.");
            byte[] reply;
            try
            {
                reply=Exchange(worker,input).WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();
            }
            finally
            {
                if (!worker.HasExited)
                {
                    worker.Kill(entireProcessTree:true);
                    worker.WaitForExit();
                }
            }
            return reply;
        }
        catch (Exception error) when (error is IOException or Win32Exception or UnauthorizedAccessException or TimeoutException)
        {
            throw new InvalidDataException($"Native plugin {error.GetType().Name}: {error.Message}",error);
        }
    }

    private static async Task<byte[]> ReadPipe(Stream input)
    {
        byte[] bytes=new byte[MaxReply+1];
        int count=await input.ReadAtLeastAsync(bytes,bytes.Length,throwOnEndOfStream:false).ConfigureAwait(false);
        if (count>MaxReply) throw new InvalidDataException("Native plugin response exceeds 64 KiB.");
        return bytes[..count];
    }

    private static async Task<byte[]> Exchange(Process worker,string context)
    {
        var output=ReadPipe(worker.StandardOutput.BaseStream);
        var errors=ReadPipe(worker.StandardError.BaseStream);
        await using (var input=worker.StandardInput.BaseStream)
            await input.WriteAsync(Encoding.UTF8.GetBytes(context)).ConfigureAwait(false);
        await worker.WaitForExitAsync().ConfigureAwait(false);
        var reply=await output.ConfigureAwait(false);
        var diagnostic=await errors.ConfigureAwait(false);
        if (worker.ExitCode!=0 || diagnostic.Length>0)
            throw new InvalidDataException($"Native plugin host exited 0x{worker.ExitCode:X8}: {Encoding.UTF8.GetString(diagnostic)}");
        return reply;
    }
}

// Only the runtime comes from the installation. The bridge is part of the
// managed assembly, not a JS filename that a mod can redirect or replace.
internal static class ElectronWorker
{
    internal static readonly string Wire=ReadBridge("Wire");
    private static readonly string Bridge=Wire+"\n"+ReadBridge("NodeHost");
    private static readonly string Events=JsonSerializer.Serialize(ScriptEntry.Events);

    internal static string ReadBridge(string name)
    {
        using var stream=typeof(ElectronWorker).Assembly.GetManifestResourceStream($"DragonRidge.{name}.cjs")
            ?? throw new InvalidDataException($"Missing embedded Electron resource {name}.");
        using var reader=new StreamReader(stream);
        return reader.ReadToEnd();
    }

    internal static void Configure(ProcessStartInfo start,string file,string operation,string member,string[] callbacks)
    {
        start.Environment.Remove("NODE_OPTIONS");
        start.Environment.Remove("NODE_PATH");
        start.Environment["ELECTRON_RUN_AS_NODE"]="1";
        start.Environment["ELECTRON_NO_ASAR"]="1";
        foreach (string arg in new[]{"-e",Bridge,"--",file,operation,member,Events,JsonSerializer.Serialize(callbacks)}) start.ArgumentList.Add(arg);
    }
}
