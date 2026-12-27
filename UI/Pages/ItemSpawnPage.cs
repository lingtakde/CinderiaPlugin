using UnityEngine;
using CinderiaPlugin.Core;
using CinderiaPlugin.Features.Spawning;
using CinderiaPlugin.UI.Theme;
using CardData = Rogue.Data.MagicCard;

namespace CinderiaPlugin.UI.Pages;

internal sealed class ItemSpawnPage : CardSpawnPage
{
    // 第 0 项为不过滤，其余依次对应 ItemLv 0-4。
    private static readonly string[] Rarities = { "全部", "白", "绿", "蓝", "紫", "橙" };

    public ItemSpawnPage() : base(Rarities)
    {
        List.MaxCount = CardListParts.MaxCount;
        List.SearchHint = "搜索名称、编号或属性";
        List.Identifier = card => card.id;
        List.Tint = GetRarityColor;
        List.Precious = card => card.ItemLv >= 4;
    }

    public override string Title => "道具";

    public override string Description => "双击获取，栏位已满时道具会掉在脚边";

    protected override CardCatalogFeature Feature => Catalog;

    private static ItemSpawnFeature Catalog => CheatApp.Features.Get<ItemSpawnFeature>();

    protected override bool Matches(CardData card, int filter) => filter == 0 || card.ItemLv == filter - 1;

    protected override string GetDetail(CardData card)
    {
        var bonuses = Catalog.GetBonuses(card);
        if (card.ItemLv is < 0 or > 4) return bonuses;
        var rarity = Rarities[card.ItemLv + 1];
        return bonuses.Length == 0 ? $"{rarity}色道具" : $"{rarity}色  ·  {bonuses}";
    }

    private static Color GetRarityColor(CardData card)
    {
        return card.ItemLv >= 0 && card.ItemLv < UiPalette.Rarity.Length
            ? UiPalette.Rarity[card.ItemLv]
            : UiPalette.TextFaint;
    }
}
