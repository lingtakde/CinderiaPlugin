using UnityEngine;
using CinderiaPlugin.Core;
using CinderiaPlugin.Features.Progression;
using CinderiaPlugin.Features.World;
using CinderiaPlugin.UI.Theme;
using CinderiaPlugin.UI.Widgets;
using static CinderiaPlugin.UI.Widgets.Controls;

namespace CinderiaPlugin.UI.Pages;

internal sealed class ProgressionPage : MenuPage
{
    private const float ButtonHeight = 34f;

    private static readonly string[] Characters = { "小黄", "小蓝", "小绿" };

    private readonly ConfirmButton load = new ConfirmButton();
    private readonly ConfirmButton unlockEverything = new ConfirmButton();

    public override string Title => "进度";

    public override string Description => "次数、解锁与存档";

    public override void Draw()
    {
        var feature = CheatApp.Features.Get<ProgressFeature>();

        using (Card("本局", out var header))
        {
            if (Button(header.Take(92f, 30f), "重开房间")) CheatApp.Features.Get<TeleportFeature>().RestartRoom();

            var (left, right) = Halves(Row(40f));
            var revives = feature.Revives;
            var rerolls = feature.Rerolls;
            if (DrawCount(left, "复活次数", ref revives)) feature.Revives = revives;
            if (DrawCount(right, "刷新次数", ref rerolls)) feature.Rerolls = rerolls;
        }

        using (Card("解锁"))
        {
            Toggle("解锁全物品", "不修改存档，新开一局后生效", CheatApp.Config.UnlockAllItems);
            Space(4f);
            var area = Grid(Characters.Length, Characters.Length, ButtonHeight);
            for (var i = 0; i < Characters.Length; i++)
            {
                var cell = Cell(area, Characters.Length, i, ButtonHeight);
                if (feature.IsUnlocked(Characters[i])) Label(cell, $"{Characters[i]}已解锁", UiTheme.HintCenter);
                else if (Button(cell, $"解锁{Characters[i]}")) feature.Unlock(Characters[i]);
            }
        }

        using (Card("存档与开发者"))
        {
            DrawSave(feature);
        }

        using (Card("全解锁", "永久修改当前存档，无法撤销"))
        {
            if (unlockEverything.Draw(Row(ButtonHeight), "解锁全部内容", "再次点击确认")) feature.UnlockEverything();
        }
    }

    // 名称、可以直接输入的次数和“无限”按钮，次数有变化时返回 true。
    private static bool DrawCount(Rect rect, string label, ref int count)
    {
        var before = count;
        var slots = new RowSlots(rect);
        if (Button(slots.Take(60f, 34f), "无限")) count = ProgressFeature.MaxCount;
        count = Stepper(slots.Take(150f, 34f), label, count, 0, ProgressFeature.MaxCount);
        Label(slots.Rest, label, UiTheme.Label);
        return count != before;
    }

    private void DrawSave(ProgressFeature feature)
    {
        var save = CheatApp.Features.Get<SaveFeature>();
        var area = Grid(3, 3, ButtonHeight);
        if (Button(Cell(area, 3, 0, ButtonHeight), "保存游戏")) save.Save();
        if (load.Draw(Cell(area, 3, 1, ButtonHeight), "读取游戏", "再次点击读取")) save.Load();
        if (Button(Cell(area, 3, 2, ButtonHeight), ProgressFeature.IsDeveloperMenuOpen ? "关闭开发者菜单" : "开发者菜单"))
        {
            feature.ToggleDeveloperMenu();
        }

        Space(4f);
        Hint("读取会先回到标题界面，再自动进入当前存档，未保存的进度会丢失");
    }
}
