using System;
using System.Collections.Generic;
using System.Linq;
using CinderiaPlugin.Core;
using CinderiaPlugin.Features.Inventory;
using CinderiaPlugin.Features.Spawning;
using CinderiaPlugin.UI.Theme;
using CinderiaPlugin.UI.Widgets;
using CardData = Rogue.Data.MagicCard;

namespace CinderiaPlugin.UI.Pages;

// 道具、符文和技能页共用的部分：按类别筛选，最后一类是收藏。
internal abstract class CardSpawnPage : MenuPage
{
    private readonly string[] filterLabels;

    private int selectedFilter;
    private IReadOnlyList<CardData> allFavorites;
    private IReadOnlyList<CardData> favorites = Array.Empty<CardData>();

    protected CardSpawnPage(params string[] filters)
    {
        filterLabels = filters.Append("收藏").ToArray();
        List = CardListParts.CreateList(Acquire, GetDetail);
        List.Filter = card => CardListParts.IsListed(card) && (ShowsFavorites || Matches(card, selectedFilter));
        List.Tools = DrawTools;
        List.Actions = DrawActions;
    }

    protected SearchableList<CardData> List { get; }

    // 选中的类别，0 表示不限。
    protected int SelectedFilter => selectedFilter;

    protected bool ShowsFavorites => selectedFilter == filterLabels.Length - 1;

    protected abstract CardCatalogFeature Feature { get; }

    // 除类别以外，Matches 还依赖的条件。
    protected virtual int Scope => 0;

    // 收藏里属于这一页的卡牌。没有变化时保持同一个数组，列表才会停在原来的位置。
    private IReadOnlyList<CardData> Favorites
    {
        get
        {
            var all = CheatApp.Features.Get<FavoriteFeature>().Items;
            if (!ReferenceEquals(all, allFavorites))
            {
                allFavorites = all;
                favorites = all.Where(Includes).ToArray();
            }

            return favorites;
        }
    }

    public override void Draw()
    {
        List.EmptyHint = ShowsFavorites ? "这里还没有收藏，单击一张卡后点下方的“收藏”" : EmptyHint;
        List.DrawFiltered(ShowsFavorites ? Favorites : Items, ref selectedFilter, filterLabels, (CardListParts.UsableScope, Scope).GetHashCode());
    }

    protected abstract bool Matches(CardData card, int filter);

    protected virtual IReadOnlyList<CardData> Items => Feature.Items;

    protected virtual string EmptyHint => null;

    protected virtual bool Includes(CardData card) => Feature.Includes(card);

    protected virtual string GetDetail(CardData card) => CardInfo.GetDetail(card);

    protected virtual void Acquire(CardData card) => CardAcquisition.Acquire(card, List.Count);

    protected virtual void DrawActions(ref RowSlots slots, CardData card) => CardListParts.DrawActions(ref slots, card, List.Count);

    protected virtual void DrawTools(ref RowSlots slots)
    {
        if (ShowsFavorites) DrawAcquireAll(ref slots);
    }

    protected void DrawAcquireAll(ref RowSlots slots)
    {
        if (Controls.Button(slots.Take(84f), "全部获取", UiTheme.PrimaryButton)) AcquireAll();
    }

    // 获取列出的全部卡牌，已经有的不会重复获取。
    protected void AcquireAll() => CheatApp.Features.Get<FavoriteFeature>().Acquire(List.Results);
}
