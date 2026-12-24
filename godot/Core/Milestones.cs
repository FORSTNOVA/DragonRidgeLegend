using System;
using System.Collections.Generic;
using System.Linq;

namespace DragonRidge;

public record Prize(string Key, string Kind, int Amount, string Title);
public record PrizeCard(string Key, string Name, string Gift, string Action, bool Enabled, bool Earned);
public record Conversation(string Key, Dictionary<string,string> Lines);

public sealed partial class Adventure
{
    public PrizeCard[] Prizes(RecordBook book) => Data.Prizes.Select(p => PrizeState(book,p)).ToArray();

    private PrizeCard PrizeState(RecordBook book, Prize prize)
    {
        var award = Data.Awards.Single(a => a.Key == prize.Key);
        bool earned = book.Earned.Contains(award.Key);
        string gift = prize.Kind switch
        {
            "gold" => $"金币  ×  {prize.Amount}",
            "potion" => $"治疗药水  ×  {prize.Amount}",
            "title" => $"称号  ·  {prize.Title}",
            _ => throw new ArgumentException("Unknown prize " + prize.Key)
        };
        (string action, bool enabled) = prize.Kind switch
        {
            _ when !earned => ("未解锁",false),
            _ when S.Stage != Stage.Village => ("请先回城",false),
            "title" => (L.Honor == prize.Key ? "卸下称号" : "佩戴称号",true),
            _ when L.Collected.Contains(prize.Key) => ("本周目已领",false),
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
            if (prize.Kind == "gold") S.Gold = checked(S.Gold + prize.Amount);
            else S.Potions += prize.Amount;
            L.Collected.Add(key);
            Announce($"已领取「{card.Name}」奖赏，获得{card.Gift}。");
        }
    }

    public string NewsFrom(Conversation person)
    {
        // Specific milestones take precedence over introductory greetings.
        string topic = person.Key switch
        {
            "elder_allen" when P.Endings.Count > 0 => "game_completed",
            "elder_allen" when S.Level >= 6 => "hero_level_6",
            "elder_allen" when S.Level >= 4 => "hero_level_4",
            "elder_allen" when S.Level >= 2 => "hero_level_2",
            "hans" when BladeEquipped => "obtained_hero_blade",
            "hans" when S.Level >= 4 => "hero_level_4",
            "martha" when S.Health * 2 < MaxHealth => "hero_hp_low",
            "martha" or "elena" when P.Endings.Count > 0 => "game_completed",
            "elena" when Defeated("dark_mage") => "defeated_zeras",
            "elena" when MetElena => "met_elena",
            _ => "default"
        };
        return person.Lines[topic];
    }
}
