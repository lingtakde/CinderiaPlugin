using System;
using System.Reflection;
using UnityEngine;
using CinderiaPlugin.Core;
using CinderiaPlugin.Features.Inventory;
using CinderiaPlugin.Features.Player;
using CinderiaPlugin.UI.Theme;
using CinderiaPlugin.UI.Widgets;
using static CinderiaPlugin.UI.Widgets.Controls;
using CardData = Rogue.Data.MagicCard;

namespace CinderiaPlugin.UI.Pages;

internal sealed class InventoryPage : MenuPage
{
    private const float TileHeight = 76f;
    private const float FieldHeight = 30f;

    // 依次对应 InventoryFeature.Resources。
    private static readonly string[] ResourceIcons = { "魂", "书页", "蜡烛", "大理石", "金币雨", "装备碎片" };
    private static readonly int[] Amounts = { 10, 100, 1000, 10000, 100000, 1000000 };
    private static readonly string[] AmountLabels = { "10", "100", "1000", "1 万", "10 万", "100 万" };
    private static readonly string[] GroupLabels = { "全部", "道具", "符文", "技能", "其他" };

    private readonly Tabs tabs = new Tabs("资源", "已拥有", "收藏", "全部卡牌", "角色字段");
    private readonly SearchableList<CardData> owned;
    private readonly SearchableList<CardData> favorites;
    private readonly SearchableList<CardData> all;
    private readonly SearchableList<FieldInfo> fields;
    private readonly ConfirmButton removeAll = new ConfirmButton();
    private readonly ConfirmButton clearFavorites = new ConfirmButton();

    private int amount = Amounts[2];
    private int ownedGroup;
    private int allGroup;

    public InventoryPage()
    {
        owned = CardListParts.CreateList(card => CardAcquisition.Acquire(card, owned.Count));
        owned.MaxCount = CardListParts.MaxCount;
        owned.Filter = card => IsInGroup(card, ownedGroup);
        owned.Badge = card => OwnedCards.Count(card) is > 1 and var count ? $"×{count}" : "";
        owned.Tools = DrawOwnedTools;
        owned.Actions = (ref RowSlots slots, CardData card) => CardListParts.DrawActions(ref slots, card, owned.Count);

        all = CardListParts.CreateList(card => CardAcquisition.Acquire(card, all.Count));
        all.MaxCount = CardListParts.MaxCount;
        all.Filter = card => IsInGroup(card, allGroup) && CardListParts.IsListed(card);
        all.Tools = CardListParts.DrawUsableOnly;
        all.Actions = (ref RowSlots slots, CardData card) => CardListParts.DrawActions(ref slots, card, all.Count);

        favorites = CardListParts.CreateList(card => Favorites.Acquire(new[] { card }));
        favorites.EmptyHint = "还没有收藏，可以收藏身上的全部卡牌，也可以在卡牌列表里逐张收藏";
        favorites.Badge = card => CardInfo.IsUsable(card) ? $"{OwnedCards.Count(card)} / {Favorites.GetCount(card)}" : $"仅{card.color}";
        favorites.Actions = DrawFavoriteActions;

        fields = new SearchableList<FieldInfo>(field => field.Name, field => field.FieldType == typeof(int) ? "整数" : "小数")
        {
            Actions = DrawFieldActions,
            Badge = field => GameAccess.Player ? Format(Fields.Get(field)) : "—",
            Prompt = "单击一项后修改数值",
            SearchHint = "搜索字段名"
        };
    }

    public override string Title => "背包";

    public override string Description => "资源、卡牌与施放消耗";

    private static InventoryFeature Feature => CheatApp.Features.Get<InventoryFeature>();

    private static FavoriteFeature Favorites => CheatApp.Features.Get<FavoriteFeature>();

    private static FieldFeature Fields => CheatApp.Features.Get<FieldFeature>();

    public override void Draw()
    {
        tabs.Draw();
        switch (tabs.Current)
        {
            case 0:
                DrawResources(Feature);
                using (Card("施放"))
                {
                    var (free, cooldown) = Halves(Row(46f));
                    Toggle(free, "免费使用", "魔力不足时也能施放", CheatApp.Config.FreeCards);
                    Toggle(cooldown, "无冷却", "技能用完立刻能再用", CheatApp.Config.NoCooldown);
                }

                break;
            case 1:
                owned.DrawFiltered(OwnedCards.Kinds, ref ownedGroup, GroupLabels);
                break;
            case 2:
                DrawFavorites(Favorites);
                break;
            case 3:
                all.DrawFiltered(Feature.Items, ref allGroup, GroupLabels, CardListParts.UsableScope.GetHashCode());
                break;
            case 4:
                using (Card("角色字段", "直接改写内部数值，有些会被游戏立刻改回去", GUILayout.ExpandHeight(true)))
                {
                    fields.Draw(Fields.Fields);
                }

                break;
        }
    }

    private void DrawResources(InventoryFeature feature)
    {
        using (Card("资源", out var header))
        {
            if (Button(header.Take(92f, 30f), "全部增加", UiTheme.PrimaryButton)) feature.AddAllResources(amount);

            var row = Row(34f);
            Label(row, "每次增加", UiTheme.Label);
            row.xMin += UiTheme.Px(88f);
            var box = new Rect(row.x, row.y, UiTheme.Px(110f), row.height);
            if (NumberBox(box, "每次增加", amount.ToString(), amount, out var typed)) amount = Mathf.Max(NumberText.ToInt(typed), 0);
            row.xMin = box.xMax + UiTheme.Px(12f);
            var active = Array.IndexOf(Amounts, amount);
            var selected = Segmented(row, active, AmountLabels);
            if (selected != active) amount = Amounts[selected];
            Space(12f);

            // 点图标按上面的数量增加，点下面的数字直接修改现有数量。
            var resources = InventoryFeature.Resources;
            var tiles = Grid(resources.Length, resources.Length, TileHeight);
            var numbers = Grid(resources.Length, resources.Length, FieldHeight);
            for (var i = 0; i < resources.Length; i++)
            {
                var resource = resources[i];
                var icon = GameImage.FromPackage(ResourceIcons[i]);
                if (IconButton(Cell(tiles, resources.Length, i, TileHeight), resource, icon, UiPalette.Resources[i]))
                {
                    feature.AddResource(resource, amount);
                }

                var value = feature.GetResource(resource);
                if (NumberBox(Cell(numbers, resources.Length, i, FieldHeight), resource, value.ToString(), value, out var target))
                {
                    feature.SetResource(resource, target);
                }
            }

            Space(6f);
            Hint("点图标增加，点下面的数字可以直接修改");
        }
    }

    private void DrawOwnedTools(ref RowSlots slots)
    {
        if (removeAll.Draw(slots.Take(84f), "全部移除")) OwnedCards.RemoveAll(owned.Results);
    }

    private void DrawFavorites(FavoriteFeature feature)
    {
        using (Card("收藏", out var header, GUILayout.ExpandHeight(true)))
        {
            if (Button(header.Take(92f, 30f), "全部获取", UiTheme.PrimaryButton)) feature.Acquire(favorites.Results);
            if (Button(header.Take(104f, 30f), "收藏身上的")) feature.AddOwned();
            if (clearFavorites.Draw(header.Take(76f, 30f), "清空")) feature.Clear();
            Label(header.Rest, "获取时补到设定的数量", UiTheme.HintRight);
            favorites.Draw(feature.Items);
        }
    }

    private static void DrawFavoriteActions(ref RowSlots slots, CardData card)
    {
        var count = Favorites.GetCount(card);
        var wanted = Stepper(slots.Take(118f), "想要的数量", count, 1, CardListParts.MaxCount);
        if (wanted != count) Favorites.SetCount(card, wanted);
        CardListParts.DrawFavorite(ref slots, card, count);
    }

    private static void DrawFieldActions(ref RowSlots slots, FieldInfo field)
    {
        var value = Fields.Get(field);
        if (NumberBox(slots.Take(140f), field.Name, Format(value), value, out var typed)) Fields.Set(field, typed);
    }

    private static bool IsInGroup(CardData card, int group) => group == 0 || group == card.kind switch
    {
        "道具" => 1,
        "左键" or "右键" or "技能" or "求援" or "冲刺" or "上弹" => 3,
        "其他" => CardInfo.GetUpgradedSkill(card) == null ? 4 : 3,
        _ => card.kind.Contains("符文") ? 2 : 4
    };

    private static string Format(float value) => value.ToString(Mathf.Abs(value) < 10000000f ? "0.##" : "G5");
}
