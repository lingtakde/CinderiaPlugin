using System.Linq;
using UnityEngine;
using CinderiaPlugin.Core;
using CinderiaPlugin.Features.World;
using CinderiaPlugin.UI.Theme;
using CinderiaPlugin.UI.Widgets;
using Rogue.Data;
using static CinderiaPlugin.UI.Widgets.Controls;

namespace CinderiaPlugin.UI.Pages;

internal sealed class TeleportPage : MenuPage
{
    private const float TileHeight = 76f;

    // 依次对应 TeleportFeature.Rewards，最后一项“无”没有路标。
    private static readonly string[] RewardSigns =
    {
        "宝箱路标", "三选一路标", "魔卡路标", "侵蚀路标", "魔镜路标", "金币路标", "蛋糕路标", "药水路标"
    };

    // 第 0 项为不过滤。
    private static readonly MapType[] Types = { default, MapType.普通战斗, MapType.事件, MapType.商店, MapType.Boss, MapType.老家 };
    private static readonly string[] TypeLabels = { "全部", "战斗", "事件", "商店", "Boss", "老家" };

    private readonly SearchableList<Map> list;

    private int selectedType;
    private Map current;

    public TeleportPage()
    {
        list = new SearchableList<Map>(
            labelSelector: map => Feature.GetLabel(map),
            detailSelector: map => Feature.GetDetail(map),
            onActivate: map => Feature.TeleportTo(map))
        {
            ActionLabel = "前往",
            Filter = map => selectedType == 0 || map.mapType == Types[selectedType],
            SearchHint = "搜索名称、编号、类型或章节",
            Icon = map => GetMapIcon(map.mapType),
            Badge = map => map == current ? "当前位置" : ""
        };
    }

    public override string Title => "传送";

    public override string Description => "前往任意地图，指定之后的奖励";

    private static TeleportFeature Feature => CheatApp.Features.Get<TeleportFeature>();

    public override void Draw()
    {
        var feature = Feature;
        if (Event.current.type == EventType.Layout) current = feature.Items.FirstOrDefault(feature.IsCurrent);

        DrawRewards(feature);
        list.DrawFiltered(feature.Items, ref selectedType, TypeLabels);
    }

    private static void DrawRewards(TeleportFeature feature)
    {
        var isRepeating = CheatApp.Config.RepeatReward.Value;
        using (Card(isRepeating ? "每关奖励" : "下一关奖励", out var header))
        {
            if (Button(header.Take(108f, 30f), "触发清场事件")) feature.TriggerRoomCleared();
            if (ToggleButton(header.Take(88f, 30f), "每关都出", isRepeating)) feature.ToggleRepeatReward();
            Label(header.Rest, feature.Reward == null ? "按游戏随机" : "再点一次恢复随机", UiTheme.HintRight);

            var rewards = TeleportFeature.Rewards;
            var tiles = Grid(rewards.Length, rewards.Length, TileHeight);
            for (var i = 0; i < rewards.Length; i++)
            {
                var icon = i < RewardSigns.Length
                    ? GameImage.FromPackage(RewardSigns[i])
                    : GameImage.FromIcon(UiIcon.Ban, UiPalette.Signs[0]);
                var tile = Cell(tiles, rewards.Length, i, TileHeight);
                if (IconButton(tile, rewards[i], icon, UiPalette.Signs[0], rewards[i] == feature.Reward))
                {
                    feature.ToggleReward(rewards[i]);
                }
            }
        }
    }

    private static GameImage GetMapIcon(MapType type) => type switch
    {
        MapType.老家 => GameImage.FromIcon(UiIcon.Home, UiPalette.Signs[0]),
        MapType.Boss => GameImage.FromPackage("Boss路标"),
        MapType.商店 => GameImage.FromPackage("商人路标"),
        MapType.事件 => GameImage.FromPackage("事件路标"),
        _ => GameImage.FromPackage("小兵路标")
    };
}
