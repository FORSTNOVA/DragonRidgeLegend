using System;
using System.Collections.Generic;
using System.Linq;

namespace DragonRidge;

public record Prize(string Key, string Kind, int Amount, string Title);
public record PrizeCard(string Key, string Name, string Gift, string Action, bool Enabled, bool Earned);
public record Conversation(string Key, Dictionary<string,string> Lines)
{
    private readonly List<(string Id, Func<Adventure,bool> Applies)> _topics=[];

    internal void Bind(Chapter chapter)
    {
        // Keep milestone priority for the four original conversations, adding
        // mod conditions in declaration order ahead of the original lines.
        string[] standard=Key switch
        {
            "elder_allen" => ["game_completed","hero_level_6","hero_level_4","hero_level_2"],
            "hans" => ["obtained_hero_blade","hero_level_4"],
            "martha" => ["hero_hp_low","game_completed"],
            "elena" => ["game_completed","defeated_zeras","met_elena"],
            _ => []
        };
        foreach (var id in Lines.Keys.Where(k=>k!="default" && !standard.Contains(k)).Concat(standard))
        {
            if (!Lines.ContainsKey(id)) throw new System.IO.InvalidDataException($"Missing conversation {id} for {Key}.");
            Func<Adventure,bool> test=id switch
            {
                "hero_hp_low" => a=>a.S.Health*2<a.MaxHealth,
                "obtained_hero_blade" => a=>a.BladeEquipped,
                "event_first_memory" => a=>a.Relation(Key).Affection>=20,
                "event_confession" => a=>a.Relation(Key).Affection>=50,
                _ when id.StartsWith("hero_level_",StringComparison.Ordinal) && int.TryParse(id[11..],out int level) &&
                    level is >0 and <=9999 => a=>a.S.Level>=level,
                _ when chapter.Conditions.ContainsKey(id) => a=>a.Flag(id),
                _ => throw new System.IO.InvalidDataException($"Invalid NpcDialogue condition {id} for {Key}.")
            };
            _topics.Add((id,test));
        }
    }

    internal string News(Adventure game)
    {
        foreach (var (id,test) in _topics)
            if (test(game)) return Lines[id];
        return Lines["default"];
    }
}

public sealed partial class Adventure
{
    public PrizeCard[] Prizes(RecordBook book) => Data.Prizes.Select(p => PrizeState(book,p)).ToArray();

    private PrizeCard PrizeState(RecordBook book, Prize prize)
    {
        var award = Data.Awards.Single(a => a.Key == prize.Key);
        bool earned = book.Earned.Contains(award.Key);
        if (!earned && Data.Extra.Hidden.Contains(award.Key))
            return new(prize.Key, "隐藏成就", "达成后揭晓", "未解锁", false, false);
        string gift = prize.Kind switch
        {
            "gold" => $"金币  ×  {prize.Amount}",
            "potion" => $"{Data.Schedule.PotionName}  ×  {prize.Amount}",
            "title" => $"称号  ·  {prize.Title}",
            "weapon" => $"武器  ·  {Map.Weapons[prize.Amount-1].Name}",
            "armor" => $"防具  ·  {Map.Armor[prize.Amount-1].Name}",
            _ => throw new ArgumentException("Unknown prize " + prize.Key)
        };
        (string action, bool enabled) = prize.Kind switch
        {
            _ when !earned => ("未解锁",false),
            _ when S.Stage != Stage.Village => ("请先回城",false),
            "title" => (L.Honor == prize.Key ? "卸下称号" : "佩戴称号",true),
            _ when L.Collected.Contains(prize.Key) => ("本周目已领",false),
            "weapon" when !WeaponUpgrade(prize.Amount) => ("已有更好武器",false),
            "armor" when Map.Armor[prize.Amount-1].Bonus <= ArmorBonus => ("已有更好防具",false),
            "weapon" or "armor" => ("领取并装备",true),
            "potion" when S.Potions + prize.Amount > Data.PotionLimit => ("药水空间不足",false),
            _ => ("领取奖励",true)
        };
        return new(prize.Key, award.Name, gift, action, enabled, earned);
    }

    // Achievements belong to the mode. The goods and their receipts travel
    // together in the same save so neither a crash nor a reload can duplicate them.
    public void TakePrize(RecordBook book, string key)
    {
        var prize = Data.Prizes.Single(p => p.Key == key);
        var card = PrizeState(book,prize);
        if (!card.Enabled) throw new InvalidOperationException($"Cannot collect {key}: {card.Action}.");
        if (prize.Kind == "title")
        {
            L.Honor = L.Honor == key ? "" : key;
            Announce($"当前称号为「{Title}」。");
        }
        else
        {
            switch (prize.Kind)
            {
                case "gold": S.Gold = checked(S.Gold + prize.Amount); break;
                case "potion": S.Potions += prize.Amount; break;
                case "weapon": EquipWeapon(prize.Amount); break;
                case "armor": P.Armor = prize.Amount; break;
                default: throw new InvalidOperationException("Unknown prize " + prize.Key);
            }
            L.Collected.Add(key);
            Announce($"已领取「{card.Name}」奖赏，获得{card.Gift}。");
            if (prize.Kind == "weapon") PlayQueue(Stage.Village);
        }
    }

    public string NewsFrom(Conversation person) => person.News(this);
}
