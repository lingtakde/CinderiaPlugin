using CinderiaPlugin.Core;
using CinderiaPlugin.Features.Spawning;
using CinderiaPlugin.UI.Widgets;
using EnemyData = Rogue.Data.Unit;

namespace CinderiaPlugin.UI.Pages;

internal sealed class EnemySpawnPage : MenuPage
{
    private const int MaxCount = 50;

    private static readonly string[] FilterLabels = { "全部", "普通", "Boss" };

    private readonly SearchableList<EnemyData> list;

    private int selectedFilter;

    public EnemySpawnPage()
    {
        list = new SearchableList<EnemyData>(
            labelSelector: unit => Feature.GetLabel(unit),
            detailSelector: unit => Feature.GetDetail(unit),
            onActivate: unit => Feature.SpawnNearPlayer(unit, list.Count))
        {
            ActionLabel = "生成",
            MaxCount = MaxCount,
            Filter = unit => selectedFilter == 0 || Feature.IsBoss(unit) == (selectedFilter == 2),
            Icon = unit => GameImage.FromPackage(Feature.IsBoss(unit) ? "Boss路标" : "小兵路标")
        };
    }

    public override string Title => "敌人";

    public override string Description => "双击在玩家附近生成怪物";

    private static EnemySpawnFeature Feature => CheatApp.Features.Get<EnemySpawnFeature>();

    public override void Draw() => list.DrawFiltered(Feature.Items, ref selectedFilter, FilterLabels);
}
