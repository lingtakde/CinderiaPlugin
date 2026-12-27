using System;
using System.Collections.Generic;
using System.Linq;
using Rogue;
using Rogue.Units;
using CinderiaPlugin.Core;
using CinderiaPlugin.Core.Logging;
using CinderiaPlugin.Features.Spawning;
using CardData = Rogue.Data.MagicCard;

namespace CinderiaPlugin.Features.Inventory;

internal sealed class InventoryFeature : CardCatalogFeature
{
    // 给之后在游戏里捡到的资源留出余量，免得超过 int 的上限变成负数。
    private const int MaxAmount = 999_999_999;

    public static readonly string[] Resources = { "魂", "书页", "蜡烛", "大理石", "金币", "碎片" };

    public override string Name => "背包";

    public int GetResource(string resource)
    {
        var player = GameAccess.Player;
        return player ? Read(player, resource) : 0;
    }

    public void SetResource(string resource, double amount)
    {
        var player = GameAccess.Player;
        if (!player)
        {
            LogBus.Warn("资源: 玩家未加载");
            return;
        }

        var before = Read(player, resource);
        Write(player, resource, amount);
        LogBus.Info($"{resource}: {before} → {Read(player, resource)}");
    }

    // 金币有上限，还可能先存进存钱罐，因此要报告实际的数量。
    public void AddResource(string resource, int amount)
    {
        var player = GameAccess.Player;
        if (!player)
        {
            LogBus.Warn("资源: 玩家未加载");
            return;
        }

        Write(player, resource, (double)Read(player, resource) + amount);
        LogBus.Info($"{resource} +{amount}，现有 {Read(player, resource)}");
    }

    public void AddAllResources(int amount)
    {
        var player = GameAccess.Player;
        if (!player)
        {
            LogBus.Warn("资源: 玩家未加载");
            return;
        }

        foreach (var resource in Resources) Write(player, resource, (double)Read(player, resource) + amount);
        LogBus.Info($"全部资源 +{amount}");
    }

    public override bool Includes(CardData card) => true;

    // 背包页面列出全部卡牌，包括被游戏禁用的。
    protected override IEnumerable<CardData> Query(ExcelData excel)
    {
        return excel.magicCards.Where(card => !string.IsNullOrEmpty(card.id));
    }

    private static int Read(Character player, string resource) => resource switch
    {
        "魂" => player.魂,
        "书页" => player.书页,
        "蜡烛" => player.蜡烛,
        "大理石" => player.大理石,
        "金币" => player.Money,
        "碎片" => player.碎片,
        _ => throw new ArgumentOutOfRangeException(nameof(resource), resource, null)
    };

    private static void Write(Character player, string resource, double amount)
    {
        var value = (int)Math.Max(0d, Math.Min(MaxAmount, Math.Round(amount)));
        switch (resource)
        {
            case "魂":
                player.魂 = value;
                break;
            case "书页":
                player.书页 = value;
                break;
            case "蜡烛":
                player.蜡烛 = value;
                break;
            case "大理石":
                player.大理石 = value;
                break;
            case "金币":
                player.Money = value;
                break;
            case "碎片":
                player.碎片 = value;
                break;
        }
    }
}
