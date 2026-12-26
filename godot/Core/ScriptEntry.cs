using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;

namespace DragonRidge;

// Wire format shared by JavaScript and the native ABI. Runtime operations
// still have to match the declarations and the active combat phase.
internal readonly record struct ScriptEntry(string Op,string Key,string Value)
{
    internal static readonly string[] Events=["onGameStart","onBattleStart","onBattleEnd","onLevelUp",
        "onItemBuy","onDeath","onStoryNode","onBossPhase","onBossTurn","onTurnStart"];

    internal static List<ScriptEntry> Decode(ReadOnlyMemory<byte> bytes)
    {
        try
        {
            using var json=JsonDocument.Parse(bytes,new JsonDocumentOptions {MaxDepth=3});
            var commands=json.RootElement;
            if (commands.ValueKind!=JsonValueKind.Array || commands.GetArrayLength()>128)
                throw new InvalidDataException("Expected an array of at most 128 operations.");
            var result=new List<ScriptEntry>();
            foreach (var row in commands.EnumerateArray())
            {
                if (row.ValueKind!=JsonValueKind.Array || row.GetArrayLength() is <2 or >3 ||
                    row[0].ValueKind!=JsonValueKind.String)
                    throw new InvalidDataException("Expected [operation, argument] or [operation, key, value].");
                string op=row[0].GetString()!;
                int n=row.GetArrayLength();
                string Text(int i)
                {
                    if (row[i].ValueKind!=JsonValueKind.String) throw new InvalidDataException($"Expected text for {op}.");
                    return row[i].GetString()!;
                }
                string Key()
                {
                    string key=Text(1);
                    if (key.Length is 0 or >96 || !System.Text.RegularExpressions.Regex.IsMatch(key,@"\A[a-zA-Z0-9_-]+\z"))
                        throw new InvalidDataException($"Invalid identifier for {op}.");
                    return key;
                }
                string Number(int i)
                {
                    if (row[i].ValueKind!=JsonValueKind.Number || !row[i].TryGetInt32(out var value) ||
                        value is < -1000000000 or > 1000000000)
                        throw new InvalidDataException($"Expected a bounded integer for {op}.");
                    return value.ToString(CultureInfo.InvariantCulture);
                }
                result.Add((op,n) switch
                {
                    ("hook",2) when Array.IndexOf(Events,Text(1))>=0 => new(op,Text(1),""),
                    ("define",3) when Text(2) is { Length: >0 and <=4096 } action && !action.Contains('\0') => new(op,Key(),action),
                    ("run" or "intent",2) => new(op,Key(),""),
                    ("var" or "set",3) => new(op,Key(),Number(2)),
                    ("gold" or "heal" or "energy",2) => new(op,"",Number(1)),
                    _ => throw new InvalidDataException($"Unknown or malformed operation {op}.")
                });
            }
            return result;
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException)
        {
            throw new InvalidDataException($"Invalid response JSON: {error.Message}",error);
        }
    }
}
