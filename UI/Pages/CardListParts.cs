using System;
using CinderiaPlugin.Core;
using CinderiaPlugin.Features.Inventory;
using CinderiaPlugin.UI.Theme;
using CinderiaPlugin.UI.Widgets;
using CardData = Rogue.Data.MagicCard;

namespace CinderiaPlugin.UI.Pages;

// 各个卡牌列表共用的部分。
internal static class CardListParts
{
    public const int MaxCount = 99;

    private static string character;
    private static string usableLabel;

    // 只列出当前角色能用的卡牌时返回角色名，换角色后列表会重新筛选。列出全部时返回空字符串。
    public static string UsableScope
    {
        get
        {
            var player = CheatApp.Config.UsableCardsOnly.Value ? GameAccess.Player : null;
            return player ? player.data.id : "";
        }
    }

    private static FavoriteFeature Favorites => CheatApp.Features.Get<FavoriteFeature>();

    public static SearchableList<CardData> CreateList(Action<CardData> acquire, Func<CardData, string> getDetail = null) =>
        new SearchableList<CardData>(CardInfo.GetLabel, getDetail ?? CardInfo.GetDetail, acquire)
        {
            ActionLabel = "获取",
            SearchHint = "搜索名称、编号、类型或角色",
            Icon = card => GameImage.FromSprite(CardInfo.GetIcon(card)),
            Tint = card => UiPalette.ForCharacter(card.color),
            Badge = GetOwned,
            Describe = CardInfo.Describe
        };

    public static bool IsListed(CardData card) => !CheatApp.Config.UsableCardsOnly.Value || CardInfo.IsUsable(card);

    public static void DrawUsableOnly(ref RowSlots slots)
    {
        var player = GameAccess.Player;
        var current = player ? player.data.id : "当前角色";
        if (current != character)
        {
            character = current;
            usableLabel = $"仅{current}";
        }

        var entry = CheatApp.Config.UsableCardsOnly;
        if (Controls.ToggleButton(slots.Take(88f), usableLabel, entry.Value)) entry.Value = !entry.Value;
    }

    // count 是收藏的数量，也是一次移除的张数。
    public static void DrawActions(ref RowSlots slots, CardData card, int count)
    {
        DrawFavorite(ref slots, card, count);
        if (OwnedCards.CanRemove(card) && Controls.Button(slots.Take(60f), "移除")) OwnedCards.Remove(card, count);
    }

    public static void DrawFavorite(ref RowSlots slots, CardData card, int count)
    {
        if (Controls.ToggleButton(slots.Take(60f), "收藏", Favorites.Contains(card))) Favorites.Toggle(card, count);
    }

    private static string GetOwned(CardData card) => OwnedCards.Count(card) switch
    {
        0 => "",
        1 => "已拥有",
        var count => $"已有 {count}"
    };
}
