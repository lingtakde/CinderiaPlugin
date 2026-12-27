using System;
using System.Linq;
using UnityEngine;
using CinderiaPlugin.Core;
using CinderiaPlugin.UI.Theme;
using static CinderiaPlugin.UI.Widgets.Controls;

namespace CinderiaPlugin.UI.Pages;

internal sealed class VisualPage : MenuPage
{
    private static readonly float[] MenuScales = { 0.8f, 1f, 1.2f, 1.5f };
    private static readonly string[] MenuScaleLabels = MenuScales.Select(value => $"{value * 100f:F0}%").ToArray();

    public override string Title => "视觉";

    public override string Description => "敌人方框与菜单外观";

    public override void Draw()
    {
        var config = CheatApp.Config;

        using (Card("敌人方框", out var header))
        {
            if (Button(header.Take(120f, 30f), "恢复默认大小"))
            {
                config.EspBoxScale.Value = (float)config.EspBoxScale.DefaultValue;
                config.EspNameFontSize.Value = (int)config.EspNameFontSize.DefaultValue;
            }

            Toggle("启用 ESP", "用烧红的角标和名牌标出敌对怪物", config.EspEnabled);
            config.EspBoxScale.Value = Slider(
                "方框大小", config.EspBoxScale.Value, 0.5f, 1.5f, $"{config.EspBoxScale.Value:F2}");
            config.EspNameFontSize.Value = Mathf.RoundToInt(Slider(
                "名称字号", config.EspNameFontSize.Value, 10f, 40f, config.EspNameFontSize.Value.ToString()));
        }

        using (Card("菜单外观", UiTheme.ScaleLimited ? "已达到当前屏幕能容纳的最大尺寸" : "已按屏幕分辨率自动缩放"))
        {
            Toggle("材质细节", "烟熏玻璃、烧红的铁面、夜林与光液", config.MenuDetails);
            Toggle("界面动效", "火线开合、流光、切页动画和平滑滚动", config.MenuAnimations);
            Toggle("点击火花", config.MenuDetails.Value && config.MenuAnimations.Value && config.MenuGlow.Value > 0
                ? "按下按钮或列表项时溅开火星"
                : "需开启材质细节、界面动效和辉光", config.MenuClickEffects);
            var glow = config.MenuGlow.Value;
            config.MenuGlow.Value = Mathf.RoundToInt(Slider("辉光强度", glow, 0f, 100f, glow == 0 ? "关闭" : $"{glow}%"));
            Space();
            Hint("菜单大小");
            Space(4f);
            var active = Array.FindIndex(MenuScales, value => Mathf.Approximately(value, config.MenuScale.Value));
            var clicked = Segmented(active, MenuScaleLabels);
            if (clicked != active)
            {
                config.MenuScale.Value = MenuScales[clicked];
            }
        }
    }
}
