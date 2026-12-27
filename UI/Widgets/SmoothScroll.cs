using UnityEngine;
using CinderiaPlugin.UI.Theme;

namespace CinderiaPlugin.UI.Widgets;

// 平滑滚轮增量。滚动条拖动、点击轨道和内容缩短时的钳位仍由 Unity 处理。
internal sealed class SmoothScroll
{
    private UiTween offset;
    private Vector2 position;
    private float scale;
    private float viewportHeight;
    private float contentHeight;

    public bool PointerInside { get; private set; }

    public void Reset()
    {
        position.y = 0f;
        offset.Snap(0f);
    }

    public float Begin(Rect viewport, Rect content, bool pointerBlocked = false)
    {
        PointerInside = !pointerBlocked && viewport.Contains(Event.current.mousePosition);
        viewportHeight = viewport.height;
        contentHeight = content.height;
        // 被菜单遮住的滚动条不能响应按下事件。
        var next = NextPosition();
        Accept(pointerBlocked && Event.current.type == EventType.MouseDown
            ? GUI.BeginScrollView(viewport, next, content, GUIStyle.none, GUIStyle.none)
            : GUI.BeginScrollView(viewport, next, content));
        return position.y;
    }

    public void End()
    {
        GUI.EndScrollView(false);
        if (PointerInside && Event.current.type == EventType.ScrollWheel)
        {
            Scroll(contentHeight - viewportHeight);
        }
    }

    private Vector2 NextPosition()
    {
        if (scale != UiTheme.Scale)
        {
            if (scale > 0f) position.y *= UiTheme.Scale / scale;
            scale = UiTheme.Scale;
            offset.Snap(position.y);
        }

        // 命中测试以最后画出的那一帧为准，按下鼠标立即停止滚动。
        if (Event.current.type == EventType.MouseDown) offset.Snap(position.y);
        if (Event.current.type == EventType.Repaint) position.y = offset.To(offset.Target);
        return position;
    }

    private void Accept(Vector2 actual)
    {
        if (actual.y != position.y) offset.Snap(actual.y);
        position = actual;
    }

    private void Scroll(float limit)
    {
        var delta = Event.current.delta.y * UiTheme.Px(22f);
        // 反向滚动时丢弃尚未走完的距离，立即跟随新的滚轮方向。
        if ((offset.Target - position.y) * delta < 0f) offset.Snap(position.y);
        offset.To(Mathf.Clamp(offset.Target + delta, 0f, Mathf.Max(0f, limit)), 0.16f);
        Event.current.Use();
    }
}
