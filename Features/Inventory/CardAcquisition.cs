using System.Collections.Generic;
using Rogue;
using Rogue.Items;
using UnityEngine;
using CinderiaPlugin.Core;
using CinderiaPlugin.Core.Logging;
using CardData = Rogue.Data.MagicCard;

namespace CinderiaPlugin.Features.Inventory;

internal static class CardAcquisition
{
    public const int SkillSlotCount = 3;

    private const int FirstSkillSlot = 2;

    // skillSlot 是主动技能要放入的栏位，从 0 开始，-1 表示自动选择。一次获取多张时只记一条日志。
    public static void Acquire(CardData card, int count = 1, int skillSlot = -1)
    {
        if (!TryGetSlots(card, out var slots, out var problem))
        {
            LogBus.Warn($"获取失败: {problem}");
            return;
        }

        var manager = MagicCard_Manager.Inst;
        var acquired = 0;
        var dropped = 0;
        string replaced = null;
        while (acquired + dropped < count)
        {
            var index = FindSlot(card.kind, slots, skillSlot, out var isOccupied);
            if (isOccupied && card.kind == "道具")
            {
                if (!DropItem(card, GameAccess.Player.transform.position)) break;
                dropped++;
                continue;
            }

            if (isOccupied) replaced = slots[index].data.id;
            // 换下来的卡只有主动技能能重新捡起，其余类型掉在地上也无法拾取，只在日志中提示。
            if (!manager.拾取魔卡(card.id, index, 在原地生成替换卡: card.kind == "技能")) break;
            acquired++;
        }

        Report(card, acquired, dropped, replaced);
    }

    // 批量获取时使用，放不下就算失败，不会丢在地上。主动技能都占满时，替换第一个不在 keep 里的。
    public static bool TryFill(CardData card, ICollection<string> keep, out string problem)
    {
        if (!TryGetSlots(card, out var slots, out problem)) return false;

        var index = FindSlot(card.kind, slots, -1, out var isOccupied);
        if (isOccupied && card.kind == "技能")
        {
            index = slots.FindIndex(FirstSkillSlot, SkillSlotCount, slot => !keep.Contains(slot.data.id));
            isOccupied = index < 0;
        }

        if (isOccupied && card.kind is "道具" or "技能") problem = $"{card.id} 放不下，{card.kind}栏已满";
        else if (!MagicCard_Manager.Inst.拾取魔卡(card.id, index, 在原地生成替换卡: card.kind == "技能")) problem = $"{card.id} 获取失败";
        return problem == null;
    }

    // 主动技能栏里的技能，空着时为空。
    public static CardData GetSkill(int skillSlot)
    {
        var manager = MagicCard_Manager.Inst;
        var card = manager ? manager.装备栏列表[FirstSkillSlot + skillSlot] : null;
        return card ? card.data : null;
    }

    private static bool TryGetSlots(CardData card, out List<MagicCard> slots, out string problem)
    {
        slots = null;
        problem = null;
        var manager = MagicCard_Manager.Inst;
        var skill = CardInfo.GetUpgradedSkill(card);
        if (!GameAccess.Player || !manager) problem = "玩家未加载";
        else if (!CardInfo.IsUsable(card)) problem = $"{card.id} 仅限角色「{card.color}」使用";
        else if (skill != null && OwnedCards.Count(skill) == 0) problem = $"{card.id} 需要先装备技能「{skill.id}」";
        else if (!manager._kind对应列表.TryGetValue(card.kind, out slots)) problem = $"{card.id} 的类型「{card.kind}」没有对应栏位";
        return problem == null;
    }

    // 返回第一个空位，全满时返回可以替换的第一格。侵蚀等卡牌没有固定栏位，编号为 -1。
    private static int FindSlot(string kind, List<MagicCard> slots, int skillSlot, out bool isOccupied)
    {
        isOccupied = false;
        if (MagicCard_Manager.只加不替换(kind)) return -1;

        // 装备栏列表由四种类型共用：0 左键、1 右键、2-4 主动技能、5 求援。
        var (first, count) = kind switch
        {
            "左键" => (0, 1),
            "右键" => (1, 1),
            "技能" when skillSlot >= 0 => (FirstSkillSlot + skillSlot, 1),
            "技能" => (FirstSkillSlot, SkillSlotCount),
            "求援" => (5, 1),
            _ => (0, slots.Count)
        };

        var index = slots.FindIndex(first, count, slot => !slot);
        isOccupied = index < 0;
        return isOccupied ? first : index;
    }

    private static bool DropItem(CardData card, Vector3 position)
    {
        var prefab = Rogue.Game.实例化预制体("道具", position);
        var item = prefab ? prefab.GetComponent<道具>() : null;
        if (!item) return false;

        item.Init(card);
        return true;
    }

    private static void Report(CardData card, int acquired, int dropped, string replaced)
    {
        if (acquired + dropped == 0)
        {
            LogBus.Error($"获取失败: {card.id}");
            return;
        }

        if (acquired == 0)
        {
            LogBus.Info($"道具栏已满，{Count(dropped)} 已掉在脚边");
            return;
        }

        var detail = "";
        if (dropped > 0) detail = $"，道具栏已满，另外 {dropped} 个掉在脚边";
        else if (replaced != null) detail = card.kind == "技能" ? $"，换下的 {replaced} 已掉在脚边" : $"，替换了 {replaced}";
        LogBus.Info($"已获取: {Count(acquired)}{detail}");

        string Count(int count) => count == 1 ? card.id : $"{card.id} ×{count}";
    }
}
