using System;
using System.Collections.Generic;
using System.Linq;
using Rogue;
using CinderiaPlugin.Core.Logging;
using CardData = Rogue.Data.MagicCard;

namespace CinderiaPlugin.Features.Inventory;

// 玩家已经拥有的卡牌：道具、符文、技能，以及侵蚀等没有栏位的卡。
internal static class OwnedCards
{
    private static readonly List<MagicCard> Empty = new List<MagicCard>();
    private static readonly List<MagicCard> Snapshot = new List<MagicCard>();

    private static IReadOnlyList<CardData> kinds = Array.Empty<CardData>();

    // 相同的卡牌只列一次，新获得的排在前面。没有变化时返回同一个数组。
    public static IReadOnlyList<CardData> Kinds
    {
        get
        {
            var cards = Cards;
            if (Snapshot.SequenceEqual(cards)) return kinds;

            Snapshot.Clear();
            Snapshot.AddRange(cards);
            kinds = Enumerable.Reverse(cards).Where(card => card).Select(card => card.data).Distinct().ToArray();
            return kinds;
        }
    }

    private static List<MagicCard> Cards
    {
        get
        {
            var manager = MagicCard_Manager.Inst;
            return manager ? manager.已拾取魔卡 : Empty;
        }
    }

    public static int Count(CardData card)
    {
        var count = 0;
        foreach (var owned in Cards)
        {
            if (owned && owned.data.id == card.id) count++;
        }

        return count;
    }

    // 普攻、右键、冲刺和上弹是角色自带的，移除后就不能操作了。项链是游戏规定不能丢的道具。
    public static bool CanRemove(CardData card) =>
        card.kind is not ("左键" or "右键" or "冲刺" or "上弹") && Cards.Exists(owned => IsRemovable(owned, card));

    // 有多张相同的卡时，从最后获得的开始移除。
    public static void Remove(CardData card, int count)
    {
        var removed = Remove(Enumerable.Reverse(Cards).Where(owned => IsRemovable(owned, card)).Take(count));
        LogBus.Info(removed > 1 ? $"已移除: {card.id} ×{removed}" : $"已移除: {card.id}");
    }

    // 移除列出的所有卡牌，跳过不能移除的。
    public static void RemoveAll(IEnumerable<CardData> cards)
    {
        var listed = new HashSet<CardData>(cards.Where(CanRemove));
        var removed = Remove(Cards.Where(owned => owned && listed.Contains(owned.data)));
        LogBus.Info(removed > 0 ? $"已移除 {removed} 张卡牌" : "没有可以移除的卡牌");
    }

    private static bool IsRemovable(MagicCard owned, CardData card) =>
        owned && owned.data.id == card.id && MagicCard.检测魔卡能不能丢(owned);

    // 移除主动技能时，游戏会一并移除它的升级。
    private static int Remove(IEnumerable<MagicCard> cards)
    {
        var removed = cards.ToList();
        foreach (var card in removed) MagicCard_Manager.Inst.移除魔卡(card);
        if (removed.Count > 0) global::UI.UI_背包面板.Inst.Refresh();
        return removed.Count;
    }
}
