using CinderiaPlugin.Core;
using CinderiaPlugin.Features.Vfx;
using CinderiaPlugin.UI.Widgets;

namespace CinderiaPlugin.UI.Pages;

internal sealed class VfxPage : MenuPage
{
    private static readonly string[] FilterLabels = { "常用", "全部" };

    private readonly SearchableList<string> list;

    private int selectedFilter;

    public VfxPage()
    {
        list = new SearchableList<string>(
            labelSelector: effect => effect,
            detailSelector: _ => "",
            onActivate: effect => Feature.SpawnAtCharacter(effect))
        {
            ActionLabel = "播放",
            Actions = DrawActions,
            Filter = effect => selectedFilter == 1 || Feature.IsCommon(effect),
            Prompt = "双击在角色处播放，也可以单击后选择在鼠标处播放",
            SearchHint = "搜索特效名"
        };
    }

    public override string Title => "特效";

    public override string Description => "在角色或鼠标位置播放游戏特效";

    private static VfxFeature Feature => CheatApp.Features.Get<VfxFeature>();

    public override void Draw() => list.DrawFiltered(Feature.Items, ref selectedFilter, FilterLabels);

    private static void DrawActions(ref RowSlots slots, string effect)
    {
        var countdown = Feature.Countdown;
        var label = countdown > 0 ? $"移到目标处，{countdown} 秒" : "3 秒后在鼠标处";
        if (Controls.Button(slots.Take(140f), label)) Feature.SpawnAtMouse(effect);
    }
}
