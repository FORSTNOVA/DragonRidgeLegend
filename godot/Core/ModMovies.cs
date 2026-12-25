using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Security.Cryptography;

namespace DragonRidge;

public static partial class Mods
{
    private static Dictionary<string,ModMovie> LinkMovies(Bindings map,Dictionary<string,Entry> entries,
        Dictionary<string,string> movies,JsonObject data)
    {
        var table=map.Tables["SkillCinematicConfig"];
        var builtins=table.Where(p=>p.Key!="_comment").ToDictionary(p=>(string)p.Value.Source["file"]!,p=>p.Key);
        var result=new Dictionary<string,ModMovie>();
        var unused=movies.Keys.ToHashSet();
        foreach (var (name,key) in builtins)
        {
            string file=name;
            bool muted=(bool)table[key].Source["muted"]!;
            if (entries.TryGetValue("SkillCinematicConfig/"+key,out var entry))
            {
                var row=entry.Value.AsObject();
                if (row.ContainsKey("file")) file=ExtensionFiles.Text(row["file"],entry.Origin);
                if (row.ContainsKey("muted")) muted=Muted(row,entry.Origin);
            }
            result.Add(key,new ModMovie(Source(file,key),muted));
        }
        foreach (var entry in entries.Values.Where(e=>e.Table=="SkillCinematicConfig" && !table.ContainsKey(e.Id)))
        {
            string id=entry.Id, at=entry.Origin;
            if (!data["Extra"]!["Targets"]!.AsObject().ContainsKey(id) &&
                (data["Extra"]!["Arts"]![id] is not JsonObject art || (string)art["Category"]! == "passive"))
                throw new InvalidDataException($"A cinematic requires a playable skill in {at}.");
            var row=Section(entry.Value,at,"file","muted","flash","flashDuration","shake","freeze");
            string file=ExtensionFiles.Text(row["file"],at+".file");
            if (row.ContainsKey("flash")!=row.ContainsKey("flashDuration"))
                throw new InvalidDataException($"Supply both flash and flashDuration in {at}.");
            var (color,alpha)=row.ContainsKey("flash") ? Rgba(row["flash"],at) : ("000000",0f);
            var cue=new Cinematic(id,color,alpha,Amount(row,"flashDuration",at,0,1500),
                Amount(row,"shake",at,0,12),Amount(row,"freeze",at,0,800));
            result.Add(id,new ModMovie(Source(file,id),row.ContainsKey("muted") && Muted(row,at),cue));
        }

        static bool Muted(JsonObject row,string at) =>
            row["muted"] is JsonValue flag && flag.TryGetValue<bool>(out var value)
                ? value : throw new InvalidDataException($"Expected a boolean muted in {at}.");

        string Source(string file,string id)
        {
            if (movies.TryGetValue(file,out var path))
            {
                unused.Remove(file);
                return path;
            }
            if (builtins.TryGetValue(file,out var target)) return $"res://Clips/{target}.ogv";
            throw new InvalidDataException($"Missing assets/skillvfx/{file} in {entries["SkillCinematicConfig/"+id].Origin}.");
        }
        if (unused.Count>0) throw new InvalidDataException("Unreferenced skill cinematic: "+movies[unused.First()]);
        return result;
    }
}

public record ModMovie(string Source,bool Muted,Cinematic? Extra=null)
{
    internal static void ValidateSource(string path)
    {
        if (new FileInfo(path).Length is < 32 or > 64*1024*1024)
            throw new InvalidDataException($"Expected a skill clip of at most 64 MiB: {path}.");
        switch (Path.GetExtension(path).ToLowerInvariant())
        {
            case ".ogv":
                InspectOgg(path);
                break;
            case ".mp4":
                using (var input=File.OpenRead(path))
                {
                    Span<byte> start=stackalloc byte[8];
                    input.ReadExactly(start);
                    if (!start[4..].SequenceEqual("ftyp"u8)) throw new InvalidDataException($"Invalid MP4: {path}.");
                }
                break;
            default: throw new InvalidDataException($"Expected MP4 or Theora OGV: {path}.");
        }
    }

    // Check the Ogg pages, Theora identification header, dimensions and last
    // frame before the player is allowed to create any decoder textures.
    private static void InspectOgg(string path)
    {
        InvalidDataException Invalid() => new($"Invalid or unsupported Theora clip (max 2560×1440, 60 fps, 10 s): {path}.");
        using var stream=File.OpenRead(path);
        Span<byte> header=stackalloc byte[27], segments=stackalloc byte[255], info=stackalloc byte[42];
        int? video=null;
        long frames=0;
        int shift=0;
        double fps=0;
        var streams=new Dictionary<int,int>();
        while (stream.Position<stream.Length)
        {
            stream.ReadExactly(header);
            if (!header[..4].SequenceEqual("OggS"u8) || header[4]!=0) throw Invalid();
            int serial=BinaryPrimitives.ReadInt32LittleEndian(header[14..]);
            int sequence=BinaryPrimitives.ReadInt32LittleEndian(header[18..]);
            if ((header[5]&2)!=0 && !streams.TryAdd(serial,0)) throw Invalid();
            if (!streams.TryGetValue(serial,out var next) || next!=sequence) throw Invalid();
            streams[serial]++;
            var sizes=segments[..header[26]];
            stream.ReadExactly(sizes);
            int bytes=0;
            foreach (byte length in sizes) bytes+=length;
            long end=stream.Position+bytes;
            if (end>stream.Length) throw Invalid();
            if (sequence==0)
            {
                if (bytes<7) throw Invalid();
                stream.ReadExactly(info[..7]);
                if (info[0]==0x80 && info[1..7].SequenceEqual("theora"u8))
                {
                    if (video!=null || bytes<42) throw Invalid();
                    stream.ReadExactly(info[7..]);
                    video=serial;
                    int width=BinaryPrimitives.ReadUInt16BigEndian(info[10..])*16;
                    int height=BinaryPrimitives.ReadUInt16BigEndian(info[12..])*16;
                    fps=BinaryPrimitives.ReadUInt32BigEndian(info[22..])/(double)BinaryPrimitives.ReadUInt32BigEndian(info[26..]);
                    shift=((info[40]&3)<<3) | (info[41]>>5);
                    if (width is <16 or >2560 || height is <16 or >1440 || !(fps is >=1 and <=60)) throw Invalid();
                }
                else if (info[0]!=1 || !info[1..7].SequenceEqual("vorbis"u8)) throw Invalid();
            }
            stream.Position=end;
            if ((header[5]&4)!=0)
            {
                streams.Remove(serial);
                if (serial==video)
                {
                    long granule=BinaryPrimitives.ReadInt64LittleEndian(header[6..]);
                    frames=(granule>>shift)+(granule&((1L<<shift)-1));
                }
            }
        }
        if (streams.Count!=0 || frames<1 || frames>fps*10) throw Invalid();
    }

    // Executable selection is outside of mod data. Only the player's own
    // absolute FFmpeg path can be run and no shell is involved.
    public string Prepare(string cache,string? ffmpeg)
    {
        if (Source.StartsWith("res://",StringComparison.Ordinal) || Source.EndsWith(".ogv",StringComparison.OrdinalIgnoreCase))
            return Source;
        using var input=File.OpenRead(Source);
        string id=Convert.ToHexString(SHA256.HashData(input));
        Directory.CreateDirectory(cache);
        string target=Path.Combine(cache,id+".ogv");
        if (Path.Exists(target))
        {
            ValidateSource(ExtensionFiles.Child(cache,Path.GetFileName(target)));
            return target;
        }
        if (string.IsNullOrEmpty(ffmpeg) || !Path.IsPathFullyQualified(ffmpeg) || !File.Exists(ffmpeg))
            throw new InvalidDataException($"MP4 首次导入需要将 DRAGONRIDGE_FFMPEG 设为 FFmpeg 程序的绝对路径。文件 {Source}");
        string temporary=Path.Combine(cache,Guid.NewGuid().ToString("N")+".ogv");
        var start=new ProcessStartInfo(ffmpeg)
        {
            CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,UseShellExecute=false,RedirectStandardError=true,
            ArgumentList = { "-nostdin","-hide_banner","-loglevel","error","-xerror","-n",
                "-protocol_whitelist","file","-f","mov","-i",Source,"-map","0:v:0","-map","0:a:0?",
                "-sn","-dn","-map_metadata","-1","-vf","scale=1280:720:flags=lanczos,setsar=1,fps=24",
                "-c:v","libtheora","-pix_fmt","yuv420p","-q:v","6","-g","48","-c:a","libvorbis","-ar","44100",
                "-ac","2","-q:a","3","-frames:v","241","-fs","67108864",temporary }
        };
        try
        {
            using var process=Process.Start(start) ?? throw new IOException("Cannot start "+ffmpeg);
            var errors=process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(60000))
            {
                process.Kill();
                process.WaitForExit();
                throw new IOException($"FFmpeg timed out converting {Source}.");
            }
            if (process.ExitCode!=0)
                throw new InvalidDataException($"FFmpeg {process.ExitCode} for {Source}: {errors.GetAwaiter().GetResult()}");
            ValidateSource(temporary);
            File.Move(temporary,target);
            return target;
        }
        catch (Win32Exception error)
        {
            throw new IOException($"Cannot run FFmpeg {ffmpeg} for {Source}: {error.Message}",error);
        }
        finally { File.Delete(temporary); }
    }
}
