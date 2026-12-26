using System;
using System.IO;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace DragonRidge;

// A page sees its own approved package. The renderer never supplies a path
// to the filesystem. Snapshot the entries already accepted by the loader.
internal sealed class WindowResources(string name,JsonObject manifest,Lazy<JsonElement> catalog)
{
    internal readonly Dictionary<string,JsonObject> Tables=[];
    internal readonly Dictionary<string,string> Lua=[];
    private readonly Dictionary<string,(string Path,byte[] Digest)> _images=[];

    internal void AddImage(string key,string path)
    {
        using var image=File.OpenRead(path);
        _images.Add(key,(path,SHA256.HashData(image)));
    }

    internal byte[] Snapshot(bool debugMode,bool isPackaged,Func<string,FileStream> create)
    {
        // Keep image bytes out of the JSON and the JS heap. Only the image
        // requested by a renderer will be converted to a data URL.
        var images=new Dictionary<string,string>();
        foreach (var (key,asset) in _images)
        {
            using var source=File.OpenRead(asset.Path);
            if (!SHA256.HashData(source).AsSpan().SequenceEqual(asset.Digest))
                throw new InvalidDataException($"Window image changed after inspection: {key}.");
            source.Position=0;
            string file=$"asset-{images.Count}.png";
            var output=create(file);
            source.CopyTo(output);
            output.Flush();
            images.Add(key,file);
        }
        return JsonSerializer.SerializeToUtf8Bytes(new {
            launch=new { safeMode=false,debugMode,isPackaged },
            package=new { name,manifest }, catalog=catalog.Value,config=Tables,lua=Lua,images
        });
    }
}
