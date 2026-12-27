using UnityEngine;
using CinderiaPlugin.UI.Theme;

namespace CinderiaPlugin.UI.Widgets;

// 点两次才会执行的按钮，用于难以恢复的操作。
internal sealed class ConfirmButton
{
    private const float Duration = 5f;

    private float pendingUntil;

    // 第一次点击只进入待确认状态，有效期内再点一次才返回 true。
    public bool Draw(Rect rect, string label, string pendingLabel = "再点确认", ButtonStyle style = null)
    {
        var isPending = Time.unscaledTime < pendingUntil;
        if (!Controls.Button(rect, isPending ? pendingLabel : label, isPending ? UiTheme.DangerButton : style)) return false;

        pendingUntil = isPending ? 0f : Time.unscaledTime + Duration;
        return isPending;
    }
}
