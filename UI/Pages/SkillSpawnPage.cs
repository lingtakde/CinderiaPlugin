using System.Collections.Generic;
using CinderiaPlugin.Core;
using CinderiaPlugin.Features.Inventory;
using CinderiaPlugin.Features.Spawning;
using CinderiaPlugin.UI.Widgets;
using CardData = Rogue.Data.MagicCard;

namespace CinderiaPlugin.UI.Pages;

internal sealed class SkillSpawnPage : CardSpawnPage
{
    private const int UpgradeFilter = 4;

    // 依次对应筛选项，第 0 项为不过滤。升级另有来源，不按类型筛选。
    private static readonly string[] Kinds = { "", "技能", "左键", "右键" };

    private readonly string[] slotLabels = new string[CardAcquisition.SkillSlotCount];

    // 玩家选中的技能栏，没有选过时为 -1。
    private int chosenSlot = -1;

    public SkillSpawnPage() : base("全部", "主动技能", "左键", "右键", "升级")
    {
    }

    public override string Title => "技能";

    public override string Description => "双击获取，换下的主动技能会掉在脚边";

    protected override CardCatalogFeature Feature => Catalog;

    protected override IReadOnlyList<CardData> Items => ShowsUpgrades ? Catalog.Upgrades : Catalog.Items;

    protected override string EmptyHint => ShowsUpgrades ? "装备主动技能后，这里会列出它们的升级" : null;

    private static SkillSpawnFeature Catalog => CheatApp.Features.Get<SkillSpawnFeature>();

    private bool ShowsUpgrades => SelectedFilter == UpgradeFilter;

    protected override bool Matches(CardData card, int filter) => filter is 0 or UpgradeFilter || card.kind == Kinds[filter];

    protected override bool Includes(CardData card) => Catalog.Includes(card) || CardInfo.GetUpgradedSkill(card) != null;

    protected override void Acquire(CardData card)
    {
        CardAcquisition.Acquire(card, skillSlot: chosenSlot);
        chosenSlot = -1;
    }

    protected override void DrawTools(ref RowSlots slots)
    {
        if (ShowsFavorites || ShowsUpgrades) DrawAcquireAll(ref slots);
        CardListParts.DrawUsableOnly(ref slots);
    }

    protected override void DrawActions(ref RowSlots slots, CardData card)
    {
        if (card.kind == "技能") DrawSlots(ref slots);
        base.DrawActions(ref slots, card);
    }

    // 列出三个技能栏里现有的技能，高亮的是新技能要放入的位置：优先放进空位，都占满时替换第一格。
    private void DrawSlots(ref RowSlots slots)
    {
        var target = chosenSlot;
        for (var i = 0; i < slotLabels.Length; i++)
        {
            var skill = CardAcquisition.GetSkill(i);
            slotLabels[i] = skill == null ? "空" : CardInfo.GetLabel(skill);
            if (target < 0 && skill == null) target = i;
        }

        if (target < 0) target = 0;
        var clicked = Controls.Segmented(slots.Take(240f), target, slotLabels);
        if (clicked != target) chosenSlot = clicked;
    }
}
