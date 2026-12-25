using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

// Exercise the generated bindings through the real manifest, JSON reader,
// reference resolution and Chapter validation. No Godot process required.
static class BindingCases
{
    private sealed record Field(string[] Paths, string Kind, decimal Max);
    private sealed record Row(JsonNode Source, Dictionary<string,Field> Fields);
    private sealed record Map(Dictionary<string,Dictionary<string,Row>> Tables);

    public static void Run()
    {
        var folder = Directory.CreateTempSubdirectory("dragonridge-fields-");
        try { Verify(new TestMod(folder.FullName)); }
        finally { folder.Delete(recursive:true); }
    }

    private static void Verify(TestMod mod)
    {
        var map = JsonSerializer.Deserialize<Map>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Bindings.json")))!;
        var baseline = JsonSerializer.SerializeToNode(mod.Load().Chapter)!;
        int count=0, rows=0, targets=0;
        foreach (var (table,records) in map.Tables)
        foreach (var (id,row) in records)
        {
            if (row.Fields.Count>0) rows++;
            foreach (var (key,field) in row.Fields)
            {
                string origin = $"{table}/{id}/{key}";
                var change = row.Source.DeepClone();
                string[] path = key.Length==0 ? [] : key.Split('.');
                var old = At(change,path);
                var value = NewValue(table,key,field,old,baseline);
                if (JsonNode.DeepEquals(old,value)) throw new Exception($"Ineffective input at {origin}");
                if (path.Length==0) change=value;
                else old.ReplaceWith(value);
                // The story-only memory starts with a zero-width gold interval.
                if (id=="memory_of_selvator" && key=="gold.0") change["gold"]![1]=4;
                if (key=="effectKey")
                {
                    mod.Use(table,"SkillEffects");
                    var effect = map.Tables["SkillEffects"][(string)old!];
                    var copy = new JsonObject { ["type"]=effect.Source["type"]!.DeepClone(),["effectKey"]=value.DeepClone() };
                    foreach (var name in effect.Fields.Keys) copy[name]=effect.Source[name]!.DeepClone();
                    mod.Table("SkillEffects",new JsonObject { [(string)value!]=copy }.ToJsonString());
                }
                else mod.Use(table);
                mod.Table(table,new JsonObject { [id]=change }.ToJsonString());
                var actual = JsonSerializer.SerializeToNode(mod.Load().Chapter)!;
                // A short replacement can collapse multiple original pages.
                var addresses = field.Kind is "passage" or "ref/passage" ? field.Paths[..1] : field.Paths;
                foreach (string address in addresses)
                {
                    string[] steps=address.Split('.');
                    if (JsonNode.DeepEquals(At(baseline,steps),At(actual,steps)))
                        throw new Exception($"No change at {address} for {origin}");
                    targets++;
                }
                count++;
            }
        }
        if (rows!=914 || count!=2015) throw new Exception($"Unexpected binding coverage: {rows} rows, {count} fields");
        Console.WriteLine($"PASS {count} mod fields in {rows} rows, {targets} effective targets");
    }

    private static JsonNode At(JsonNode node, string[] path)
    {
        foreach (string name in path)
            node = node is JsonArray ? node[int.Parse(name,CultureInfo.InvariantCulture)]! : node[name]!;
        return node;
    }

    private static JsonNode NewValue(string table, string key, Field field, JsonNode old, JsonNode baseline)
    {
        string text=old.ToString();
        switch (key)
        {
            case "special": return text=="charge" ? "0" : "charge";
            case "weaponPool": return "weapon_2|weapon_1|weapon_3|weapon_4";
            case "armorPool": return "armor_1|armor_3";
            case "npcKey": return text=="npc_hans" ? "npc_martha" : "npc_hans";
            case "sfxKey": return "sfx_special_heal";
            case "effectKey": return "test_redirect";
            case "goldMin" or "goldMax" when table=="EnemyConfig":
                // The active templates and older enemy rows have different amounts.
                int current=(int)At(baseline,field.Paths[0].Split('.'));
                return (current+(key=="goldMin" ? -3 : 3)).ToString(CultureInfo.InvariantCulture);
        }
        switch (field.Kind)
        {
            case "integer" or "decimalText" or "number":
                decimal start=decimal.Parse(text,NumberStyles.Float,CultureInfo.InvariantCulture);
                decimal step=field.Kind=="number" ? 0.01m : 1;
                decimal amount=start+step>field.Max ? start-step : start+step;
                if (old.GetValueKind()==JsonValueKind.String) return amount.ToString(CultureInfo.InvariantCulture);
                return amount;
            case "text" or "passage": return table=="LocalText_en" ? "Ridge" : "新";
            case "ref/text" or "ref/passage": return text=="hero_name_rio" ? "npc_name_hans" : "hero_name_rio";
            case "shelf": return text=="weapon" ? "armor" : "weapon";
            case "boolean": return !(bool)old;
            case "attackTag": return text=="magic" ? "melee" : "magic";
            case "travelFlag": return text=="" ? "forest_cleared" : "";
            case "ailment": return "poison";
            case "season": return text=="winter" ? "spring" : "winter";
            case "town": return text=="boulder" ? "ashford" : "boulder";
            case "rgba": return "rgba(32,46,54,0.6)";
            case "elenaSchedule": return "woods|random|0.45|cavern|always|peak|always";
            default: throw new Exception($"Unhandled field type {field.Kind} in {table}/{key}");
        }
    }
}
