namespace CinderiaPlugin.UI.Theme;

// 一帧内所有 IMGUI 事件取同一个时间，暂停、变速和额外的鼠标事件都不会改变动画速度。
internal static class UiMotion
{
    public static double Now { get; private set; }
    public static bool Enabled { get; private set; }

    public static void BeginFrame(double unscaledTime, bool enabled)
    {
        Now = unscaledTime;
        Enabled = enabled;
    }

    // 周期动效按绝对时间取样，关闭动效时停在各自的初始位置。
    public static float Phase(float seconds, float offset = 0f)
    {
        var cycles = (Enabled ? Now / seconds : 0d) + offset;
        return (float)(cycles - System.Math.Floor(cycles));
    }

    public static float EaseOut(float progress)
    {
        if (progress <= 0f) return 0f;
        if (progress >= 1f) return 1f;

        var remaining = 1f - progress;
        return 1f - remaining * remaining * remaining;
    }
}

internal struct UiTween
{
    private bool initialized;
    private double startedAt;
    private float from;
    private float duration;

    public float Target { get; private set; }

    public void Snap(float value)
    {
        initialized = true;
        from = Target = value;
    }

    // 首次绘制直接显示真实状态；快速反向操作时，从当前画面连续过渡到新目标。steady 为真时匀速变化。
    public float To(float target, float seconds = 0.15f, bool steady = false)
    {
        if (!initialized || !UiMotion.Enabled || seconds <= 0f)
        {
            Snap(target);
            return target;
        }

        var current = Target;
        if (from != Target)
        {
            var progress = (float)(UiMotion.Now - startedAt) / duration;
            if (progress >= 1f)
            {
                from = Target;
            }
            else
            {
                current = from + (Target - from) * (steady ? progress : UiMotion.EaseOut(progress));
            }
        }

        if (Target != target)
        {
            from = current;
            Target = target;
            startedAt = UiMotion.Now;
            duration = seconds;
        }

        return current;
    }
}
