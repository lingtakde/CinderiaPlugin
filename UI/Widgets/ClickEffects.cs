using UnityEngine;
using CinderiaPlugin.UI.Rendering;
using CinderiaPlugin.UI.Theme;

namespace CinderiaPlugin.UI.Widgets;

// 固定保留最近四次按下的位置。坐标相对窗口保存，拖动或缩放菜单时火星跟随原位置。
internal sealed class ClickEffects
{
    private const float Duration = 0.62f;
    private readonly (Vector2 Point, double Start)[] bursts = new (Vector2, double)[4];
    private int count;

    public void Play(Vector2 point) => bursts[count++ % bursts.Length] = (point / UiTheme.Scale, UiMotion.Now);

    public void Clear() => count = 0;

    public void Draw()
    {
        if (count == 0) return;
        if (!UiMotion.Enabled || UiTheme.Glow <= 0f)
        {
            Clear();
            return;
        }

        for (var i = Mathf.Max(0, count - bursts.Length); i < count; i++)
        {
            var (point, start) = bursts[i % bursts.Length];
            var progress = (float)(UiMotion.Now - start) / Duration;
            if (progress < 1f) Surfaces.Burst(point * UiTheme.Scale, progress, i % 97);
        }
    }
}
