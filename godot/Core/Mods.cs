using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace DragonRidge;

public sealed record ModPack(Chapter Chapter, string Variant, Dictionary<string, string> Art, List<string> Report);

public static class Mods
{
    private sealed record Field(string[] Paths, string Kind, double Min, double Max);
    private sealed record Row(JsonNode Source, Dictionary<string, Field> Fields);
    private sealed record Bindings(Dictionary<string, int[]> Art, Dictionary<string, Dictionary<string, Row>> Tables);
    private sealed record Package(string Directory, string Name, string Version, int Priority, string[] Files);
    private sealed record Change(string Source, string Row, string Target, JsonNode Value, int Replaced = 0);

    private static Package ReadManifest(string root, string name)
    {
        string folder = ExtensionFiles.Child(root, name, true);
        string path = ExtensionFiles.Child(folder, "mod.manifest.json");
        var manifest = ExtensionFiles.ObjectFile(path);
        if (manifest.ContainsKey("luaScripts") && manifest["luaScripts"] is not JsonArray {Count:0})
            throw new InvalidDataException($"Scripts are not supported in {path}.");
        string version = ExtensionFiles.Text(manifest["version"],path+"/version");
        if (manifest["priority"] is not JsonValue value || !value.TryGetValue<int>(out int priority))
            throw new InvalidDataException($"Expected an integer priority in {path}.");
        if (manifest["files"] is not JsonArray files)
            throw new InvalidDataException($"Expected a files array in {path}.");
        string[] names = files.Select(item => ExtensionFiles.Text(item,path+"/files")).ToArray();
        if (names.Distinct(StringComparer.OrdinalIgnoreCase).Count() != names.Length)
            throw new InvalidDataException($"Duplicate file in {path}.");
        return new(folder, name, version, priority, names);
    }

    public static ModPack Load(string root, string source, string bindings, bool safeMode)
    {
        var art = new Dictionary<string,string>();
        var report = new List<string>();
        if (safeMode || !Path.Exists(Path.Combine(root,"Mods")))
        {
            report.Add(safeMode ? "安全模式已开启，未读取外部模组。" : "未安装数据或图像模组。");
            return new(Chapter.Read(source), "", art, report);
        }
        string mods = ExtensionFiles.Child(root,"Mods",true);
        var map = Documents.Read<Bindings>(bindings);
        var data = JsonNode.Parse(source)!.AsObject();
        var owners = new Dictionary<string, string>();
        var records = new Dictionary<string, List<Change>>();
        var packages = Directory.GetDirectories(mods).Select(dir => ReadManifest(mods, Path.GetFileName(dir)))
            .OrderBy(p => p.Priority).ThenBy(p => p.Name, StringComparer.Ordinal).ToArray();
        if (packages.Length == 0) report.Add("Mods 目录中没有已安装的模组。");

        void Register(string key, string name)
        {
            if (owners.TryGetValue(key, out var previous))
            {
                if (previous == name) throw new InvalidDataException($"Duplicate row in {name}: {key}.");
                report.Add($"覆盖    {key}    {previous} → {name}");
            }
            owners[key] = name;
        }

        foreach (var package in packages)
        {
            report.Add($"模组    {package.Name}    v{package.Version}    优先级 {package.Priority}");
            foreach (var file in package.Files)
            {
                string path = ExtensionFiles.Child(package.Directory, file);
                string table = Path.GetFileNameWithoutExtension(path);
                if (!path.EndsWith(".json", StringComparison.OrdinalIgnoreCase) || !map.Tables.TryGetValue(table, out var rows))
                    throw new InvalidDataException($"Unsupported table {path}.");
                var contents = ExtensionFiles.ObjectFile(path);
                if (contents.Count == 0) throw new InvalidDataException($"Empty mod table: {path}.");
                foreach (var (id, patch) in contents)
                {
                    string key = table + "/" + id;
                    if (!rows.TryGetValue(id, out var row) || patch is null or JsonObject {Count:0} or JsonArray {Count:0})
                        throw new InvalidDataException($"Unknown row or empty record {key} in {path}.");
                    Register(key, package.Name);
                    var changes = new List<Change>();
                    ReadFields(row, row.Source, patch, "", path, key, data, changes);
                    records[key] = changes;
                }
                report.Add($"数据    {table}    {contents.Count} 项");
            }
            if (Path.Exists(Path.Combine(package.Directory, "assets")))
            {
                string assets = ExtensionFiles.Child(package.Directory, "assets/Art", true);
                foreach (string entry in Directory.GetFiles(assets).Order(StringComparer.Ordinal))
                {
                    string file = Path.GetFileName(entry);
                    if (file.EndsWith(".import", StringComparison.Ordinal)) continue; // Godot importer metadata.
                    string path = ExtensionFiles.Child(assets, file);
                    if (!map.Art.TryGetValue(file, out var size))
                        throw new InvalidDataException($"Unknown art resource {path}.");
                    InspectPng(path, size);
                    Register("Art/" + file, package.Name);
                    art["res://Art/" + file] = path;
                    report.Add($"图像    {file}    {size[0]} × {size[1]}");
                }
            }
        }

        // Resolve whole rows before writing values, so a lower priority field
        // cannot leak through when a higher priority file replaces that row.
        var targets = new Dictionary<string, Change>();
        foreach (var package in packages)
        foreach (var (key, changes) in records.Where(r => owners[r.Key] == package.Name))
        foreach (var change in changes)
        {
            if (targets.TryGetValue(change.Target, out var other) && other.Row != key)
            {
                if (owners[other.Row] == package.Name && !JsonNode.DeepEquals(change.Value, other.Value))
                    throw new InvalidDataException($"Conflicting settings for {change.Target} in {other.Source} and {change.Source}.");
                report.Add($"同一字段    {other.Row} → {key}");
            }
            targets[change.Target] = change;
        }
        string baseline = data.ToJsonString();
        var passages = new List<(JsonArray Lines, int Start, Change Edit)>();
        foreach (var change in targets.Values)
        {
            var (parent, field) = Target(data, change.Target);
            if (change.Replaced == 0)
            {
                var value = change.Value.DeepClone();
                if (parent is JsonArray items) items[int.Parse(field,CultureInfo.InvariantCulture)] = value;
                else parent[field] = value;
            }
            else
            {
                var lines = parent.Parent!.AsArray();
                passages.Add((lines,lines.IndexOf(parent),change));
            }
        }
        // Apply later passages first. Growing or shrinking one cannot shift
        // the original index of an earlier speaker in the same episode.
        foreach (var (lines, start, edit) in passages.OrderByDescending(p => p.Start))
        {
            string speaker = (string)lines[start]!["Voice"]!;
            for (int i=0; i<edit.Replaced; i++) lines.RemoveAt(start);
            int at = start;
            foreach (var page in edit.Value.AsArray())
                lines.Insert(at++,new JsonObject { ["Voice"]=speaker, ["Body"]=(string)page! });
        }
        string json = data.ToJsonString();
        string variant = json == baseline ? "" : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json)))[..16];
        try { return new(Chapter.Read(json), variant, art, report); }
        catch (InvalidDataException error)
        {
            var files = targets.Values.Select(c => c.Source).Distinct();
            throw new InvalidDataException($"{error.Message} Check {string.Join(", ", files)}",error);
        }
    }

    private static void InspectPng(string path, int[] size)
    {
        using var stream = File.OpenRead(path);
        Span<byte> header = stackalloc byte[24];
        if (stream.Length is < 24 or > 33554432)
            throw new InvalidDataException($"Expected a PNG up to 32 MiB at {path}.");
        stream.ReadExactly(header);
        ReadOnlySpan<byte> png = [137,80,78,71,13,10,26,10];
        if (!header[..8].SequenceEqual(png) || !header[12..16].SequenceEqual("IHDR"u8) ||
            BinaryPrimitives.ReadInt32BigEndian(header[16..20]) != size[0] ||
            BinaryPrimitives.ReadInt32BigEndian(header[20..]) != size[1])
            throw new InvalidDataException($"Expected {size[0]} x {size[1]} PNG at {path}.");
    }

    private static void ReadFields(Row row, JsonNode? original, JsonNode? input, string field, string file,
        string key, JsonObject data, List<Change> changes)
    {
        string origin = $"{file} / {key}.{field}";
        if (input is JsonObject properties && original is JsonObject source)
        {
            foreach (var (name, value) in properties)
            {
                if (!source.ContainsKey(name)) throw new InvalidDataException($"Unknown field {name} in {origin}.");
                ReadFields(row, source[name], value, field.Length == 0 ? name : field+"."+name, file, key, data, changes);
            }
        }
        else if (input is JsonArray items && original is JsonArray values && items.Count == values.Count)
        {
            for (int i=0; i<items.Count; i++)
                ReadFields(row, values[i], items[i], field.Length==0 ? i.ToString(CultureInfo.InvariantCulture) : field+"."+i, file, key, data, changes);
        }
        else if (row.Fields.TryGetValue(field, out var rule))
        {
            if (rule.Kind == "passage")
            {
                // The original includes markup and edits made during story adaptation.
                // An unchanged row must leave the exact native pages intact.
                if (!JsonNode.DeepEquals(input, original))
                {
                    var pages = Paginate(input,rule,origin);
                    changes.Add(new(file,key,rule.Paths[0],pages,rule.Paths.Length));
                }
            }
            else foreach (string target in rule.Paths)
            {
                var (parent, name) = Target(data, target);
                var current = parent is JsonArray entries ? entries[int.Parse(name,CultureInfo.InvariantCulture)]! : parent[name]!;
                var value = JsonNode.DeepEquals(input, original) ? current : ConvertField(input, rule, origin, data);
                changes.Add(new(file, key, target, value));
            }
        }
        else if (!JsonNode.DeepEquals(input, original))
            throw new InvalidDataException($"Structural field cannot be changed: {origin}.");
    }

    private static JsonArray Paginate(JsonNode? input, Field rule, string origin)
    {
        string text = ExtensionFiles.Text(input,origin).ReplaceLineEndings("\n");
        if (text.Length > rule.Max || text.Any(c => char.IsControl(c) && c != '\n'))
            throw new InvalidDataException($"Invalid passage or exceeds {rule.Max} characters: {origin}.");
        text = Regex.Replace(text, @"<br\s*/?>", "\n", RegexOptions.IgnoreCase | RegexOptions.NonBacktracking);
        text = Regex.Replace(text, "<[^>]+>", "", RegexOptions.NonBacktracking);
        text = text.Replace("{townName}", "阿什福德村",StringComparison.Ordinal);
        var pages = new JsonArray();
        foreach (var line in text.Split('\n',StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            string rest = line;
            while (rest.Length > 88)
            {
                int stop = rest.LastIndexOfAny(['。','？','！','；','，','、','…'],84,85);
                int end = stop < 0 ? 82 : stop+1;
                if (rest[end] is '”' or '」' or '"') end++;
                if (char.IsHighSurrogate(rest[end-1])) end--;
                pages.Add(rest[..end]);
                rest = rest[end..];
            }
            pages.Add(rest);
        }
        if (pages.Count==0) throw new InvalidDataException($"Empty narrative: {origin}.");
        return pages;
    }

    private static JsonNode ConvertField(JsonNode? input, Field rule, string origin, JsonObject data)
    {
        if (rule.Kind == "season")
            return ExtensionFiles.Text(input, origin) switch
            {
                "spring" => 3, "summer" => 6, "autumn" => 9, "winter" => 12,
                _ => throw new InvalidDataException($"Unknown calendar season in {origin}.")
            };
        if (rule.Kind is "text" or "town")
        {
            var text = ExtensionFiles.Text(input, origin);
            if (rule.Kind == "town")
            {
                var towns = data["World"]!["Towns"]!.AsArray();
                for (int i=0; i<towns.Count; i++) if ((string)towns[i]!["Key"]! == text) return i;
                throw new InvalidDataException($"Unknown town {text} in {origin}.");
            }
            if (text.Length > rule.Max || text.Any(c => char.IsControl(c) && c != '\n'))
                throw new InvalidDataException($"Invalid text or exceeds {rule.Max} characters: {origin}.");
            return text;
        }
        if (input is not JsonValue number || !double.TryParse(number.ToString(), NumberStyles.Float,
            CultureInfo.InvariantCulture,out double n) || !double.IsFinite(n) || n < rule.Min || n > rule.Max ||
            rule.Kind != "number" && n != Math.Truncate(n))
            throw new InvalidDataException($"Expected {rule.Kind} in [{rule.Min},{rule.Max}]: {origin}.");
        return rule.Kind switch
        {
            "decimalText" => n.ToString(CultureInfo.InvariantCulture),
            "integer" => (int)n,
            "number" => n,
            _ => throw new InvalidDataException($"Invalid binding {rule.Kind}.")
        };
    }

    private static (JsonNode Parent, string Field) Target(JsonNode root, string path)
    {
        string[] parts = path.Split('.');
        JsonNode parent = root;
        foreach (string part in parts[..^1])
            parent = parent is JsonArray ? parent[int.Parse(part)]! : parent[part]!;
        return (parent, parts[^1]);
    }
}
