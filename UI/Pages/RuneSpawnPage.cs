using CinderiaPlugin.Core;
using CinderiaPlugin.Features.Spawning;
using CinderiaPlugin.UI.Widgets;
using CardData = Rogue.Data.MagicCard;

namespace CinderiaPlugin.UI.Pages;

internal sealed class RuneSpawnPage : CardSpawnPage
{
    // 依次对应筛选项，第 0 项为不过滤。
    private static readonly string[] Kinds = { "", "左键符文", "右键符文", "冲刺符文", "通用符文" };

    private readonly ConfirmButton acquireAll = new ConfirmButton();

    public RuneSpawnPage() : base("全部", "左键", "右键", "冲刺", "通用") => List.MaxCount = CardListParts.MaxCount;

    public override string Title => "符文";

    public override string Description => "双击获取，同一个符文可以叠加";

    protected override CardCatalogFeature Feature => CheatApp.Features.Get<RuneSpawnFeature>();

    protected override int Scope => CheatApp.Config.UpgradedRunesOnly.Value ? 1 : 0;

    // 强化版的编号以“+”结尾。
    protected override bool Matches(CardData card, int filter) =>
        (filter == 0 || card.kind == Kinds[filter]) && (!CheatApp.Config.UpgradedRunesOnly.Value || card.id.EndsWith("+"));

    protected override void DrawTools(ref RowSlots slots)
    {
        if (ShowsFavorites)
        {
            DrawAcquireAll(ref slots);
        }
        else
        {
            // 列出的符文可能有几百个，需要确认一次。
            if (acquireAll.Draw(slots.Take(84f), "全部获取")) AcquireAll();
            var upgraded = CheatApp.Config.UpgradedRunesOnly;
            if (Controls.ToggleButton(slots.Take(76f), "强化版", upgraded.Value)) upgraded.Value = !upgraded.Value;
        }

        CardListParts.DrawUsableOnly(ref slots);
    }
}
