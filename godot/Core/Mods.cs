using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace DragonRidge;

public sealed record ModPack(Chapter Chapter, string Variant, Dictionary<string, string> Art, Dictionary<string,ModMovie> Movies, List<string> Report);

public static partial class Mods
{
    private sealed record Field(string[] Paths, string Kind, double Min, double Max);
    private sealed record Row(JsonNode Source, Dictionary<string, Field> Fields);
    private sealed record Bindings(Dictionary<string, int[]> Art, Dictionary<string,string> Paths,
        Dictionary<string, Dictionary<string, Row>> Tables);
    private sealed record Binary(string File,string[] Callbacks,bool Persistent);
    private sealed record Package(string Directory, string Name, string Version, int Priority, (string Path,string Key)[] Files,
        string[] Lua, string[] JavaScript, Binary[] Native, Dictionary<string,Binary> NodeModules, string[] Pages, WindowResources? Resources, string MainStory);
    private sealed record Change(string Source, string Row, string Target, JsonNode Value, int Replaced = 0);
    private sealed record Entry(string File, string Table, string Id, JsonNode Value, bool Replacement=false)
    {
        public string Key => Table+"/"+Id;
        public string Origin => File+" / "+Key;
    }

    private static Package ReadManifest(string root, string name, Lazy<JsonElement> catalog)
    {
        string folder = ExtensionFiles.Child(root, name, true);
        string path = ExtensionFiles.Child(folder, "mod.manifest.json");
        var manifest = ExtensionFiles.ObjectFile(path);
        // Electron defines priority zero for a manifest with no priority, and
        // permits image-only packages with no files or version field.
        int priority=0;
        if (manifest.ContainsKey("priority") && (manifest["priority"] is not JsonValue number || !number.TryGetValue(out priority)))
            throw new InvalidDataException($"Expected an integer priority in {path}.");
        string version = manifest.ContainsKey("version") ? "v"+ExtensionFiles.Text(manifest["version"],path+"/version") : "未标版本";
        string[] List(string field)
        {
            if (!manifest.ContainsKey(field)) return [];
            if (manifest[field] is not JsonArray items) throw new InvalidDataException($"Expected a {field} array in {path}.");
            var names=items.Select(item=>ExtensionFiles.Text(item,path+"/"+field).Replace('\\','/')).ToArray();
            if (names.Distinct(StringComparer.OrdinalIgnoreCase).Count() != names.Length)
                throw new InvalidDataException($"Duplicate {field} in {path}.");
            return names;
        }
        // main.js#get-mod-config starts at config/. Native packages explicitly
        // name config/... or use a flat directory without a config folder.
        bool hasConfig=Path.Exists(Path.Combine(folder,"config"));
        var files=List("files").Select(f=>(Path:hasConfig && !f.StartsWith("config/",StringComparison.Ordinal)
            ? "config/"+f : f,Key:f)).ToArray();
        if (files.Select(f=>f.Path).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=files.Length)
            throw new InvalidDataException($"Duplicate config path in {path}.");
        string main=manifest.ContainsKey("mainStory") ? Identifier(manifest["mainStory"],path+".mainStory") : "";
        var js=List("jsScripts");
        var pages=List("electronPages");
        if (manifest.ContainsKey("electronPages") && (pages.Length==0 || js.Length==0 || pages.Any(f=>!f.EndsWith(".html",StringComparison.OrdinalIgnoreCase))))
            throw new InvalidDataException($"electronPages requires HTML files and jsScripts in {path}.");

        var paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Binary ReadBinary(JsonNode? node,bool library)
        {
            string field=library ? "nodeModules" : "nativePlugins";
            string file=ExtensionFiles.Text(node is JsonObject config ? config["file"] : node,path+"/"+field).Replace('\\','/');
            if (!paths.Add(file)) throw new InvalidDataException($"Duplicate plugin in {path}/{field}: {file}.");
            bool isNode=file.EndsWith(".node",StringComparison.OrdinalIgnoreCase);
            if ((library || node is JsonObject) && !isNode)
                throw new InvalidDataException($"Expected an Electron .node in {path}/{field}: {file}.");
            if (node is not JsonObject options) return new(file,[],false);
            if (options.Count!=2) throw new InvalidDataException($"Unexpected options for {path}/{field}/{file}.");
            if (library)
            {
                if (options["session"] is not JsonValue flag || !flag.TryGetValue<bool>(out var enabled) || !enabled)
                    throw new InvalidDataException($"Use session: true for a stateful nodeModules entry in {path}: {file}.");
                return new(file,[],true);
            }
            if (options["callbacks"] is not JsonArray { Count:>0 } list)
                throw new InvalidDataException($"Expected nativePlugins callbacks in {path}: {file}.");
            var callbacks=list.Select(v=>ExtensionFiles.Text(v,path+"/callbacks")).Order(StringComparer.Ordinal).ToArray();
            if (callbacks.Distinct().Count()!=callbacks.Length ||
                callbacks.Any(h=>h!="load" && !ScriptEntry.Events.Contains(h)))
                throw new InvalidDataException($"Duplicate or unknown callbacks in {path}: {file}.");
            return new(file,callbacks,false);
        }
        Binary[] native=[];
        if (manifest.ContainsKey("nativePlugins"))
        {
            if (manifest["nativePlugins"] is not JsonArray entries)
                throw new InvalidDataException($"Expected an array for nativePlugins in {path}.");
            native=entries.Select(item=>ReadBinary(item,false)).ToArray();
        }
        var modules=new Dictionary<string,Binary>(StringComparer.Ordinal);
        if (manifest.ContainsKey("nodeModules"))
        {
            if (manifest["nodeModules"] is not JsonObject {Count:>0} imports || js.Length==0)
                throw new InvalidDataException($"nodeModules needs an alias-to-file object and jsScripts in {path}.");
            foreach (var (alias,value) in imports)
            {
                if (!Regex.IsMatch(alias,@"\A[A-Za-z][A-Za-z0-9_-]{0,63}\z",RegexOptions.NonBacktracking) ||
                    alias=="electron" && pages.Length!=0)
                    throw new InvalidDataException($"Invalid nodeModules alias in {path}: {alias}.");
                modules.Add(alias,ReadBinary(value,true));
            }
        }
        return new(folder,name,version,priority,files,List("luaScripts"),js,native,modules,pages,
            pages.Length>0 ? new WindowResources(name,manifest,catalog) : null,main);
    }

    public static ModPack Load(string root, string source, string bindings, bool safeMode, NativeSession? session=null)
    {
        var art = new Dictionary<string,string>();
        var report = new List<string>();
        var movies = new Dictionary<string,string>();
        if (safeMode || !Path.Exists(Path.Combine(root,"Mods")))
        {
            report.Add(safeMode ? "安全模式已开启，未读取外部模组。" : "未安装数据或图像模组。");
            return new(Chapter.Read(source), "", art, [], report);
        }
        string mods = ExtensionFiles.Child(root,"Mods",true);
        var map = Documents.Read<Bindings>(bindings);
        var data = JsonNode.Parse(source)!.AsObject();
        var owners = new Dictionary<string, string>();
        var declared = new List<Entry>();
        var entries = new Dictionary<string,Entry>();
        var scripts=new List<ScriptSource>();
        var plugins=new Dictionary<string,NativePlugin>();
        // The original preload returns the source tables, before mod overrides.
        // Only build this shared snapshot when an approved page actually opens.
        var catalog=new Lazy<JsonElement>(()=>JsonSerializer.SerializeToElement(map.Paths.ToDictionary(
            file=>file.Value,file=>map.Tables[file.Key].ToDictionary(row=>row.Key,row=>row.Value.Source))));
        var packages = Directory.GetDirectories(mods).Select(dir => ReadManifest(mods, Path.GetFileName(dir),catalog))
            .OrderBy(p => p.Priority).ThenBy(p => p.Name, StringComparer.Ordinal).ToArray();
        if (packages.Length == 0) report.Add("Mods 目录中没有已安装的模组。");

        void Register(string key, string name)
        {
            if (owners.TryGetValue(key, out var previous))
            {
                if (previous == name) throw new InvalidDataException($"Duplicate resource in {name}: {key}.");
                report.Add($"覆盖    {key}    {previous} → {name}");
            }
            owners[key] = name;
        }

        foreach (var package in packages)
        {
            report.Add($"模组    {package.Name}    {package.Version}    优先级 {package.Priority}");
            (string Id,string Full) ScriptPath(string folder,string script)
            {
                if (scripts.Count>=32) throw new InvalidDataException($"Maximum 32 script files at {package.Directory}.");
                string relative=folder+"/"+script;
                return (package.Name+"/"+relative,ExtensionFiles.Child(package.Directory,relative));
            }

            void Scripts(string[] files,string field,string folder,string suffix,string language)
            {
                foreach (string script in files)
                {
                    if (!script.EndsWith(suffix,StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException($"Invalid {field} entry in {package.Directory}: {script}");
                    var (id,full)=ScriptPath(folder,script);
                    var entry=ScriptSource.Read(id,full,language);
                    scripts.Add(entry);
                    if (language=="Lua" && package.Resources is { } resources) resources.Lua.Add(script,entry.Code);
                    report.Add($"{language}    {script}");
                }
            }

            void Native(Binary binary,string? alias,bool page=false)
            {
                string file=binary.File;
                string type=Path.GetExtension(file).ToLowerInvariant() switch
                {
                    ".dll" => "DLL",
                    ".node" => "Electron .node",
                    ".html" when page => "Electron HTML",
                    _ => throw new InvalidDataException($"Invalid nativePlugins entry in {package.Directory}: {file}")
                };
                var (id,full)=ScriptPath(page ? "web" : "native",file);
                var plugin=NativePlugin.Inspect(root,id,full,alias,binary.Callbacks,binary.Persistent,page ? package.Resources : null);
                plugins.Add(id,plugin);
                scripts.Add(new(id,plugin.Signature));
                report.Add(alias is null ? $"{type}    {file}" : $"{type}    {alias} → {file}");
            }

            Scripts(package.Lua,"luaScripts","lua",".lua","Lua");
            Scripts(package.JavaScript,"jsScripts","js",".js","JavaScript");
            foreach (var native in package.Native) Native(native,null);
            foreach (var (alias,file) in package.NodeModules.OrderBy(pair=>pair.Key,StringComparer.Ordinal)) Native(file,alias);
            foreach (string page in package.Pages) Native(new(page,[],true),"electron",true);
            foreach (var (file,tableKey) in package.Files)
            {
                string path = ExtensionFiles.Child(package.Directory, file);
                string table = Path.GetFileNameWithoutExtension(path);
                if (IsGraphTable(table) || table=="BossConfig") map.Tables.TryAdd(table,[]);
                if (!path.EndsWith(".json", StringComparison.OrdinalIgnoreCase) || !map.Tables.ContainsKey(table))
                    throw new InvalidDataException($"Unsupported table {path}.");
                var contents = ExtensionFiles.ObjectFile(path);
                if (package.Resources is { } resources)
                    resources.Tables.Add(tableKey,contents.DeepClone().AsObject());
                if (contents.Count == 0) throw new InvalidDataException($"Empty mod table: {path}.");
                foreach (var (id, patch) in contents)
                {
                    if (patch is null or JsonObject {Count:0} or JsonArray {Count:0} ||
                        !Regex.IsMatch(id,@"^[A-Za-z0-9_-]{1,96}$",RegexOptions.NonBacktracking))
                        throw new InvalidDataException($"Invalid id or empty record {table}/{id} in {path}.");
                    bool mainRow=package.MainStory!="" &&
                        IsGraphTable(table) && patch is JsonObject graph && graph.ContainsKey("startNode");
                    var entry=new Entry(path,table,id,patch,mainRow);
                    if (table == "EnemyPoolConfig") entry = ExpandPool(entry);
                    if (entries.TryGetValue(entry.Key, out var previous) && owners[entry.Key] == package.Name)
                        report.Add($"同包后文件覆盖    {entry.Key}    {Path.GetRelativePath(package.Directory, previous.File)} → {file}");
                    else Register(entry.Key,package.Name);
                    declared.Add(entry);
                    entries[entry.Key]=entry;
                }
                report.Add($"数据    {table}    {contents.Count} 项");
            }
            ReadAssets(package,map,art,movies,Register,report);
        }
        var baseline=data.DeepClone().AsObject();
        var campaigns=packages.Where(p=>p.MainStory!="").ToArray();
        if (campaigns.Length>1)
            throw new InvalidDataException($"Multiple mainStory campaigns: {string.Join(", ",campaigns.Select(p=>p.Name))}.");
        if (campaigns.Length==1)
        {
            var mod=campaigns[0];
            if (!entries.Values.Any(e=>e.Replacement && e.Table.StartsWith("Story",StringComparison.Ordinal) && e.Id==mod.MainStory && owners[e.Key]==mod.Name))
                throw new InvalidDataException($"Missing or overridden mainStory {mod.MainStory} in {mod.Directory}.");
            data["Extra"]!["MainStory"]=mod.MainStory;
            report.Add($"主线    {mod.MainStory}");
        }
        if (scripts.Count>0) data["Extra"]!["Scripts"]=System.Text.Json.JsonSerializer.SerializeToNode(scripts);
        var strings=new Strings(map,entries);
        AddSites(data,map,entries,strings,art);
        var poolKeys = PoolKeys(entries);
        poolKeys.UnionWith(GraphOpponents(entries,map).Where(id=>
            map.Tables["EnemyConfig"].ContainsKey(id) || entries.ContainsKey("EnemyConfig/"+id)));
        var plot = new Plot(map,entries,strings);
        var records = new Dictionary<string,List<Change>>();
        foreach (var entry in declared)
        {
            string key=entry.Key;
            bool effective=entries[key]==entry;
            if (!entry.Replacement && map.Tables[entry.Table].TryGetValue(entry.Id,out var row))
            {
                // A table export contains unchanged aliases for some live
                // fields. They must not override another table's actual edit.
                if (JsonNode.DeepEquals(row.Source,entry.Value)) continue;
                // Direct references to EnemyConfig supersede its historical alias
                // to the template. Normalize and validate that independent foe once.
                if (entry.Table == "EnemyConfig" && poolKeys.Contains(entry.Id)) continue;
                if (entry.Table=="TownNarrative" && entry.Id!="_global_completed")
                {
                    ReadNotices(data,entry,row,effective);
                    continue;
                }
                var changes = new List<Change>();
                // Check shadowed patches too, without changing the live story graph.
                var reader = effective ? plot : new Plot(map,entries,strings);
                JsonNode patch = ScalarFields(entry,reader.Read(entry,row),row);
                if (entry is {Table:"NpcSchedule",Id:"schedule_elena"} && patch is JsonObject schedule &&
                    schedule.ContainsKey("schedule"))
                {
                    ReadVisits(entry,data,changes);
                    patch = schedule.DeepClone();
                    patch.AsObject().Remove("schedule");
                }
                if (entry.Table == "EnemyPoolConfig" && IsFormationList(entry))
                {
                    patch = entry.Value.DeepClone();
                    patch.AsObject().Remove("formations");
                }
                ReadFields(row,row.Source,patch,"",entry.File,key,data,changes,strings);
                if (effective) records[key]=changes;
            }
            else if (entry.Table=="TownNarrative")
            {
                if (!data["Extra"]!["TownDetails"]!.AsObject().ContainsKey(entry.Id))
                    throw new InvalidDataException($"Unknown town for {entry.Origin}.");
                ReadNotices(data,entry,new Row(new JsonArray(),[]),effective);
            }
            else if (IsGraphTable(entry.Table))
            {
                if (entry.Value is not JsonObject) throw new InvalidDataException($"Expected a story graph in {entry.Origin}.");
            }
            else if (entry.Table is not ("LocalText_zh-CN" or "LocalText_en" or "WeaponConfig" or "ArmorConfig" or "EnemyTemplateConfig" or "EnemyConfig" or "SkillConfig" or "SkillEffects" or "SkillCinematicConfig" or "DialogueConfig"
                or "AchievementConfig" or "AchievementReward" or "CalendarEvents" or "TitleConfig" or "EnemyPoolConfig"
                or "NpcConfig" or "NpcDialogue" or "NpcSchedule" or "ActivityConfig"
                or "LevelNarrative" or "QuestConfig" or "TownConfig" or "ZoneConfig" or "BossConfig"))
                throw new InvalidDataException($"Unknown row in {entry.Origin}.");
            else if (entry.Value is not JsonObject)
                throw new InvalidDataException($"Expected an object in {entry.Origin}.");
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
        LinkResidents(data,map,entries,strings,art);
        LinkActivities(data,map,entries,strings);
        LinkQuests(data,map,entries,strings);
        ApplyAdditions(data,map,entries,strings,art,targets,poolKeys);
        CompileArts(data,map,entries,strings);
        LinkEffects(data,map,entries);
        var slotTitles=LinkProgress(data,map,entries,strings);
        LinkScenarios(data,map,entries,targets);
        ApplyCatalog(data, map, entries);
        plot.Compile(data,passages);
        plot.CompileGraphs(data,art);
        CheckImages(art,data["World"]!,data);
        LinkAreaGreetings(data,map,entries,strings);
        var clips=LinkMovies(map,entries,movies,data);
        strings.CheckReferences();
        string json = data.ToJsonString();
        string variant = SaveNamespace(data,targets,map,baseline,slotTitles);
        // No plugin runs until every requested file has been explicitly approved.
        foreach (var plugin in plugins.Values) plugin.Authorize(session);
        try { return new(Chapter.Read(json,plugins), variant, art, clips, report); }
        catch (InvalidDataException error) when (entries.Count>0)
        {
            var files = entries.Values.Select(e => e.File).Distinct();
            throw new InvalidDataException($"{error.Message} Check {string.Join(", ", files)}",error);
        }
    }

    private static string SaveNamespace(JsonObject effective,Dictionary<string,Change> changes,Bindings map,
        JsonObject original,Dictionary<string,string> slotTitles)
    {
        // The 0.5 filenames hash the compact chapter. Exclude newly exposed
        // metadata when it was not edited. A new equipment ID/key, an actual
        // rule change or added enemy must still produce its own save namespace.
        var snapshot=effective.DeepClone().AsObject();
        foreach (var (path,title) in slotTitles)
        {
            var (parent,key)=Target(snapshot,path);
            parent[key]=title;
        }
        snapshot.Remove("Catalog");
        original.Remove("Catalog");
        foreach (var field in new[]{"SkillCues","PotionSound","Shopkeeper","Innkeeper","LastVisit"})
        {
            snapshot["Extra"]!.AsObject().Remove(field);
            original["Extra"]!.AsObject().Remove(field);
        }
        if (JsonNode.DeepEquals(snapshot,original)) return "";
        // Existing 1-front formations keep the original save namespace.
        foreach (var region in snapshot["World"]!["Regions"]!.AsArray())
        foreach (var group in region!["Groups"]!.AsArray())
            if ((int)group!["Front"]! == 1) group.AsObject().Remove("Front");
        // Raw text is also present at each gameplay destination. A translated
        // display alone must not move an existing campaign to a different slot.
        // Only new or changed bindings contribute to the namespace of 0.5–0.7 packs.
        for (int i=0; i<original["Awards"]!.AsArray().Count; i++)
            snapshot["Awards"]![i]!.AsObject().Remove("Id");
        for (int i=0; i<original["Guild"]!["Calendar"]!.AsArray().Count; i++)
        {
            var day=snapshot["Guild"]!["Calendar"]![i]!.AsObject();
            foreach (string name in new[]{"Season","Probability","Category"})
                if (JsonNode.DeepEquals(day[name],original["Guild"]!["Calendar"]![i]![name])) day.Remove(name);
        }
        var extra = snapshot["Extra"]!.AsObject();
        foreach (var field in extra.Select(p => p.Key).ToArray())
            if (JsonNode.DeepEquals(extra[field], original["Extra"]![field])) extra.Remove(field);
        if (extra.Count == 0) snapshot.Remove("Extra");
        if (!changes.Keys.Any(k=>k.StartsWith("Cover.",StringComparison.Ordinal))) snapshot.Remove("Cover");
        if (!changes.ContainsKey("ElenaChance")) snapshot.Remove("ElenaChance");
        foreach (string field in new[]{"Level","Experience","Unarmed","Unarmored","BaseXp","XpStep"})
            if (!changes.ContainsKey("Hero."+field)) snapshot["Hero"]!.AsObject().Remove(field);
        foreach (var (name,table) in new[]{("Weapons","WeaponConfig"),("Armor","ArmorConfig")})
            foreach (var item in snapshot["World"]![name]!.AsArray())
                if (map.Tables[table].ContainsKey((string)item!["Id"]!)) item.AsObject().Remove("Key");
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(snapshot.ToJsonString())))[..16];
    }

    private static (int Width,int Height) InspectPng(string path)
    {
        using var stream = File.OpenRead(path);
        Span<byte> header = stackalloc byte[24];
        if (stream.Length is < 24 or > 33554432)
            throw new InvalidDataException($"Expected a PNG up to 32 MiB at {path}.");
        stream.ReadExactly(header);
        ReadOnlySpan<byte> png = [137,80,78,71,13,10,26,10];
        int width=BinaryPrimitives.ReadInt32BigEndian(header[16..20]);
        int height=BinaryPrimitives.ReadInt32BigEndian(header[20..]);
        if (!header[..8].SequenceEqual(png) || !header[12..16].SequenceEqual("IHDR"u8) ||
            width is < 1 or > 4096 || height is < 1 or > 4096)
            throw new InvalidDataException($"Expected PNG up to 4096 x 4096 at {path}.");
        return (width,height);
    }

    private static (string Color,float Alpha) Rgba(JsonNode? input,string origin)
    {
        var match=Regex.Match(ExtensionFiles.Text(input,origin),
            @"^rgba\(\s*(\d{1,3})\s*,\s*(\d{1,3})\s*,\s*(\d{1,3})\s*,\s*([0-9.]+)\s*\)$",RegexOptions.NonBacktracking);
        if (!match.Success || !byte.TryParse(match.Groups[1].Value,out byte r) || !byte.TryParse(match.Groups[2].Value,out byte g) ||
            !byte.TryParse(match.Groups[3].Value,out byte b) || !float.TryParse(match.Groups[4].Value,NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,out float a) || a is <0 or >1)
            throw new InvalidDataException($"Invalid cinematic rgba in {origin}.");
        return ($"{r:x2}{g:x2}{b:x2}",a);
    }

    private static void ReadFields(Row row, JsonNode? original, JsonNode? input, string field, string file,
        string key, JsonObject data, List<Change> changes, Strings strings)
    {
        string origin = $"{file} / {key}.{field}";
        if (input is JsonObject properties && original is JsonObject source)
        {
            foreach (var (name, value) in properties)
            {
                if (!source.ContainsKey(name)) throw new InvalidDataException($"Unknown field {name} in {origin}.");
                ReadFields(row, source[name], value, field.Length == 0 ? name : field+"."+name, file, key, data, changes, strings);
            }
        }
        else if (input is JsonArray items && original is JsonArray values && items.Count == values.Count)
        {
            for (int i=0; i<items.Count; i++)
                ReadFields(row, values[i], items[i], field.Length==0 ? i.ToString(CultureInfo.InvariantCulture) : field+"."+i, file, key, data, changes, strings);
        }
        else if (row.Fields.TryGetValue(field, out var rule))
        {
            if (JsonNode.DeepEquals(input,original)) return;
            if (rule.Kind.StartsWith("ref/",StringComparison.Ordinal))
            {
                string id=ExtensionFiles.Text(input,origin);
                input=strings.Resolve(id,origin);
                rule=rule with { Kind=rule.Kind[4..] };
            }
            if (rule.Kind=="rgba")
            {
                var (color,alpha)=Rgba(input,origin);
                changes.Add(new(file,key,rule.Paths[0],color));
                changes.Add(new(file,key,rule.Paths[1],alpha));
            }
            else if (rule.Kind=="passage")
                changes.Add(new(file,key,rule.Paths[0],Paginate(input,rule,origin),rule.Paths.Length));
            else foreach (string target in rule.Paths)
                changes.Add(new(file,key,target,ConvertField(input,rule,origin,data)));
        }
        else if (!JsonNode.DeepEquals(input, original))
            throw new InvalidDataException($"Structural field cannot be changed: {origin}.");
    }

    internal static string[] Passages(string value) =>
        Paginate(value,new Field([],"passage",1,4096),"localization").Select(p=>(string)p!).ToArray();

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
        if (rule.Kind == "boolean")
            return input is JsonValue boolean && boolean.TryGetValue<bool>(out var flag)
                ? flag : throw new InvalidDataException($"Expected a boolean in {origin}.");
        if (rule.Kind == "attackTag")
        {
            string tag=Identifier(input,origin);
            if (tag is not ("melee" or "ranged" or "magic" or "pierce" or "aoe"))
                throw new InvalidDataException($"Unsupported targetTag {tag} in {origin}.");
            return tag;
        }
        if (rule.Kind == "travelFlag")
        {
            if (JsonNode.DeepEquals(input,"")) return "";
            return Identifier(input,origin);
        }
        if (rule.Kind == "shelf")
            return ExtensionFiles.Text(input,origin) switch
            {
                "weapon" => "weapon", "armor" => "armor", "potion" => "potion",
                _ => throw new InvalidDataException($"Expected weapon, armor or potion in {origin}.")
            };
        if (rule.Kind == "ailment")
            return ExtensionFiles.Text(input,origin) switch
            {
                "bleed" => "bleed", "poison" => "poison",
                _ => throw new InvalidDataException($"Expected bleed or poison in {origin}.")
            };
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
        return ConvertNumber(input,rule,origin);
    }

    private static JsonNode ConvertNumber(JsonNode? input,Field rule,string origin)
    {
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
