using UnityEngine;
using CinderiaPlugin.Core;
using CinderiaPlugin.Features.Visual;
using CinderiaPlugin.UI.Rendering;
using CinderiaPlugin.UI.Theme;
using CinderiaPlugin.UI.Widgets;

namespace CinderiaPlugin.UI;

// 敌人的方框和名牌。
internal sealed class EspOverlay
{
    private const float EnterDuration = 0.4f;
    private const float Margin = 3f;
    private const float Gap = 4f;
    private const float BaseHeat = 0.92f;

    public void Draw()
    {
        var targets = CheatApp.Features.Get<EspFeature>().Track(UiMotion.Now, UiMotion.Enabled);
        if (targets.Count == 0) return;

        var previous = GUI.color;
        foreach (var target in targets) DrawBox(target, previous);
        // 名牌最后画，不会被别的方框划过。
        UiTheme.EnemyName.fontSize = CheatApp.Config.EspNameFontSize.Value;
        foreach (var target in targets) DrawName(target, previous);
        GUI.color = previous;
    }

    // 敌人出现时，角标从外围收拢并从白热冷却下来；死后留在原地熄灭。
    private static void DrawBox(EspTarget target, Color tint)
    {
        var age = Age(target);
        var enter = UiMotion.EaseOut(age / EnterDuration);
        var remains = Remains(target);
        GUI.color = UiPalette.WithAlpha(tint, Mathf.Clamp01(age * 8f) * remains);
        var frame = Surfaces.Grow(Frame(target), UiTheme.Px(18f * (1f - enter)));
        Surfaces.Target(frame, (BaseHeat + 0.45f * (1f - enter)) * remains, target.Seed);
    }

    private static void DrawName(EspTarget target, Color tint)
    {
        var style = UiTheme.EnemyName;
        var padding = Mathf.Round(style.fontSize * 0.42f);
        var bar = Mathf.Max(2f, Mathf.Round(style.fontSize * 0.14f));
        var text = Controls.TextWidth(target.Name, style);
        var width = bar + text + 2f * padding;
        var height = Mathf.Round(style.fontSize * 1.42f);
        var bottom = Mathf.Min(target.Above.y, Frame(target).y) - UiTheme.Px(Gap);
        var rect = new Rect(
            Mathf.Round(Mathf.Clamp(target.Above.x - width / 2f, 0f, Screen.width - width)),
            Mathf.Round(Mathf.Max(bottom - height, 0f)),
            width,
            height);

        GUI.color = UiPalette.WithAlpha(tint, Mathf.Clamp01(Age(target) * 5f - 0.4f) * Remains(target));
        Surfaces.Plate(rect, bar, target.Seed);
        Controls.DrawText(new Rect(rect.x + bar + padding, rect.y, text, height), target.Name, style, UiPalette.OnAccent);
    }

    // 角标离开模型一点，不压住轮廓。
    private static Rect Frame(EspTarget target) => Surfaces.Grow(target.Box, UiTheme.Px(Margin));

    private static float Age(EspTarget target) => UiMotion.Enabled ? (float)(UiMotion.Now - target.AppearedAt) : float.MaxValue;

    private static float Remains(EspTarget target) => 1f - (float)(UiMotion.Now - target.SeenAt) / EspFeature.LeaveDuration;
}
