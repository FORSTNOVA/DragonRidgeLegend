using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace DragonRidge;

public sealed record PluginIdentity(string Id,string Sha256);

public sealed class PluginApprovalRequired(PluginIdentity plugin)
    : IOException($"Native plugin requires approval for this launch: {plugin.Id} SHA-256 {plugin.Sha256}")
{
    public PluginIdentity Plugin { get; } = plugin;
}

// The executable is chosen by the application. Neither mod data nor saves
// can grant permissions or supply a command to run.
public sealed class NativeSession(string hostPath)
{
    private readonly HashSet<PluginIdentity> _approved=[];
    public void Approve(PluginIdentity plugin) => _approved.Add(plugin);

    internal string Host(PluginIdentity plugin)
    {
        if (!_approved.Contains(plugin)) throw new PluginApprovalRequired(plugin);
        if (!OperatingSystem.IsWindows() || RuntimeInformation.ProcessArchitecture!=Architecture.X64)
            throw new InvalidDataException($"Windows x64 required for {plugin.Id}.");
        if (!Path.IsPathFullyQualified(hostPath) || !File.Exists(hostPath))
            throw new FileNotFoundException($"Missing native plugin host for {plugin.Id}: {hostPath}",hostPath);
        return hostPath;
    }
}

internal sealed class NativePlugin(string root,PluginIdentity identity)
{
    internal PluginIdentity Identity => identity;
    private string _host=null!;
    private const int MaxReply=65536;

    private static string Fingerprint(FileStream file)
    {
        if (file.Length is 0 or >32*1024*1024)
            throw new InvalidDataException($"Expected a DLL of 1 byte to 32 MiB at {file.Name}.");
        return Convert.ToHexString(SHA256.HashData(file));
    }

    internal static NativePlugin Inspect(string root,string id,string path)
    {
        foreach (char ch in id)
            if (char.IsControl(ch) || char.GetUnicodeCategory(ch)==System.Globalization.UnicodeCategory.Format)
                throw new InvalidDataException("Control and formatting characters are prohibited in plugin paths.");
        using var file=File.OpenRead(path);
        return new(root,new(id,Fingerprint(file)));
    }

    internal void Authorize(NativeSession? session)
    {
        if (session is null) throw new PluginApprovalRequired(identity);
        _host=session.Host(identity);
    }

    internal List<ScriptEntry> Run(string hook,Dictionary<string,object> context)
    {
        try
        {
            string path=ExtensionFiles.Child(root,"Mods/"+identity.Id);
            // Deny writes and deletion while the helper loads this exact file.
            using var file=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read);
            if (Fingerprint(file)!=identity.Sha256)
                throw new InvalidDataException("Native plugin changed after approval. Restart and verify the new fingerprint.");
            var start=new ProcessStartInfo
            {
                FileName=_host, UseShellExecute=false, CreateNoWindow=true,
                WorkingDirectory=Path.GetDirectoryName(_host)!,
                RedirectStandardInput=true, RedirectStandardOutput=true, RedirectStandardError=true,
                ArgumentList={file.Name,hook}
            };
            using var worker=new Process { StartInfo=start };
            if (!worker.Start()) throw new InvalidDataException($"Cannot start {_host}.");
            byte[] reply;
            try
            {
                string input=hook=="load" ? "{}" : (string)context["json"];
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
            return ScriptEntry.Decode(reply);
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
