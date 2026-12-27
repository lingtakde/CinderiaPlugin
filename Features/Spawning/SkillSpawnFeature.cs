using System;
using System.Collections.Generic;
using System.Linq;
using CinderiaPlugin.Core;
using CinderiaPlugin.Features.Inventory;
using CardData = Rogue.Data.MagicCard;

namespace CinderiaPlugin.Features.Spawning;

internal sealed class SkillSpawnFeature : CardCatalogFeature
{
    private const int UpgradesPerSkill = 6;

    private readonly CardData[] equipped = new CardData[CardAcquisition.SkillSlotCount];
    private IReadOnlyList<CardData> upgrades = Array.Empty<CardData>();

    public override string Name => "技能";

    // 已装备的主动技能的升级。正常游戏里每个技能只能从 6 种里选 3 种。技能没有变化时返回同一个数组。
    public IReadOnlyList<CardData> Upgrades
    {
        get
        {
            var isChanged = false;
            for (var i = 0; i < equipped.Length; i++)
            {
                var skill = CardAcquisition.GetSkill(i);
                isChanged |= skill != equipped[i];
                equipped[i] = skill;
            }

            if (isChanged) upgrades = equipped.Where(skill => skill != null).Distinct().SelectMany(GetUpgrades).ToArray();
            return upgrades;
        }
    }

    public override bool Includes(CardData card) => card.kind is "技能" or "左键" or "右键";

    private static IEnumerable<CardData> GetUpgrades(CardData skill) => Enumerable.Range(1, UpgradesPerSkill)
        .Select(index => GameAccess.Excel.GetMagicCard(skill.id + index))
        .Where(card => card != null);
}
