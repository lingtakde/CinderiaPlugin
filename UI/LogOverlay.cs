using System;
using System.Collections.Generic;
using BepInEx.Logging;
using UnityEngine;
using CinderiaPlugin.Core.Logging;
using CinderiaPlugin.UI.Rendering;
using CinderiaPlugin.UI.Theme;
using CinderiaPlugin.UI.Widgets;

namespace CinderiaPlugin.UI;

// 菜单打开时显示完整日志面板；菜单隐藏时只在右下角短暂提示最新消息，不长期遮挡画面。
internal sealed class LogOverlay
{
    private const float Width = 380f;
    private const float Height = 220f;
    private const float Margin = 16f;
    private const float MinWidth = 132f;
    private const float ToastWidth = 420f;
    private const float MinHeight = 96f;
    private const float MinMargin = 8f;
    private const int MaxToasts = 4;
    private const float ToastDuration = 5f;
    private const float ToastFade = 0.6f;
    private const float NewLineGlow = 1.2f;

    public static readonly Vector2 MinimumSpace = new Vector2(MinWidth + 2f * MinMargin, MinHeight + 2f * MinMargin);

    private readonly SmoothScroll scroll = new SmoothScroll();
    private readonly GUIContent content = new GUIContent();
    private readonly List<(float Top, float Height, string Time)> lines = new List<(float, float, string)>();
    private readonly float[] toastHeights = new float[MaxToasts];
    private LogEntry[] entries = Array.Empty<LogEntry>();
    private GUIStyle panelStyle;
    private GUIStyle toastStyle;
    private float measuredWidth;
    private float contentHeight;
    private string countLabel;

    public Rect Bounds { get; private set; }
    public bool HasToasts { get; private set; }

    // 只在 Layout 时接收新快照。换行测量和时间文字在日志或尺寸变化时更新。
    public void Refresh()
    {
        var latest = LogBus.GetSnapshot();
        if (!ReferenceEquals(latest, entries))
        {
            entries = latest;
            countLabel = $"{entries.Length} 条";
            HasToasts = entries.Length > 0;
            measuredWidth = 0f;
            Array.Clear(toastHeights, 0, toastHeights.Length);
        }

        if (HasToasts && (DateTime.Now - entries[entries.Length - 1].Time).TotalSeconds >= ToastDuration)
        {
            HasToasts = false;
        }
    }

    public void DrawPanel(Rect menu)
    {
        Bounds = PanelBounds(menu);
        Surfaces.Shade(Bounds);
        Surfaces.Glass(Bounds);
        var compact = Bounds.height < UiTheme.Px(128f);
        var padding = UiTheme.Px(Bounds.width < UiTheme.Px(174f) ? 10f : 16f);
        var header = new Rect(Bounds.x + padding, Bounds.y, Bounds.width - padding * 2f, UiTheme.Px(compact ? 34f : 42f));
        Controls.Label(header, "运行日志", UiTheme.CardTitle);
        Controls.Label(header, countLabel, UiTheme.HintRight);
        Surfaces.Fill(new Rect(header.x, header.yMax, header.width, UiTheme.LineWidth), UiPalette.Divider);

        var gap = UiTheme.Px(compact ? 6f : 10f);
        var view = new Rect(header.x, header.yMax + gap, header.width, Bounds.height - header.height - gap * 2f);
        var width = view.width - UiTheme.ScrollbarWidth;
        var timeWidth = Bounds.width >= UiTheme.Px(270f) ? UiTheme.Px(68f) : 0f;
        var timeHeight = timeWidth > 0f ? 0f : UiTheme.Px(18f);
        var textWidth = width - timeWidth;
        MeasureLines(textWidth, timeHeight);
        var top = scroll.Begin(view, new Rect(0f, 0f, width, contentHeight), menu.Contains(Event.current.mousePosition));
        if (Event.current.type == EventType.Repaint)
        {
            var now = DateTime.Now;
            for (var i = 0; i < lines.Count; i++)
            {
                var line = lines[i];
                if (line.Top > top + view.height) break;
                if (line.Top + timeHeight + line.Height < top) continue;

                var entry = entries[entries.Length - 1 - i];
                Controls.Label(new Rect(0f, line.Top, UiTheme.Px(66f), UiTheme.Px(18f)), line.Time, UiTheme.LogTime);
                var text = new Rect(timeWidth, line.Top + timeHeight, textWidth, line.Height);
                // 新消息刚出现时是热的，随后冷却成正常颜色。
                var heat = UiMotion.Enabled ? Mathf.Clamp01(1f - (float)(now - entry.Time).TotalSeconds / NewLineGlow) : 0f;
                Controls.DrawText(text, entry.Message, UiTheme.LogText, Color.Lerp(GetColor(entry.Level), UiPalette.AccentText, heat));
            }
        }

        scroll.End();
    }

    private static Rect PanelBounds(Rect menu)
    {
        var width = UiTheme.Px(Width);
        var height = UiTheme.Px(Height);
        var margin = UiTheme.Px(Margin);
        var rect = new Rect(Screen.width - width - margin, Screen.height - height - margin, width, height);
        if (!rect.Overlaps(menu)) return rect;

        // 左右空间不够换行时，优先用上下方的宽面板。空间紧张时先收窄外边距。
        var right = Screen.width - menu.xMax;
        var bottom = Screen.height - menu.yMax;
        var horizontal = Mathf.Max(menu.xMin, right);
        var vertical = Mathf.Max(menu.yMin, bottom);
        if (horizontal < UiTheme.Px(174f) + margin * 2 && vertical >= UiTheme.Px(MinimumSpace.y) - UiTheme.LineWidth)
        {
            var inset = Mathf.Min(margin, Mathf.Floor((vertical - UiTheme.Px(MinHeight)) / 2f));
            rect.height = Mathf.Min(height, vertical - inset * 2f);
            rect.y = bottom >= menu.yMin ? Screen.height - inset - rect.height : inset;
        }
        else if (horizontal >= UiTheme.Px(MinimumSpace.x) - UiTheme.LineWidth)
        {
            var inset = Mathf.Min(margin, Mathf.Floor((horizontal - UiTheme.Px(MinWidth)) / 2f));
            rect.width = Mathf.Min(width, horizontal - inset * 2f);
            rect.x = right >= menu.xMin ? Screen.width - inset - rect.width : inset;
        }

        return rect;
    }

    private void MeasureLines(float width, float timeHeight)
    {
        if (panelStyle == UiTheme.LogText && measuredWidth == Bounds.width) return;

        panelStyle = UiTheme.LogText;
        measuredWidth = Bounds.width;
        contentHeight = 0f;
        lines.Clear();
        for (var i = entries.Length - 1; i >= 0; i--)
        {
            content.text = entries[i].Message;
            var height = Mathf.Ceil(UiTheme.LogText.CalcHeight(content, width));
            lines.Add((contentHeight, height, entries[i].Time.ToString("HH:mm:ss")));
            contentHeight += timeHeight + height + UiTheme.Px(7f);
        }
    }

    public void DrawToasts()
    {
        var now = DateTime.Now;
        var width = UiTheme.Px(ToastWidth);
        var margin = UiTheme.Px(Margin);
        var padding = UiTheme.ToastPadding.padding;
        var bottom = Screen.height - margin;
        var previous = GUI.color;
        if (toastStyle != UiTheme.LogText)
        {
            toastStyle = UiTheme.LogText;
            Array.Clear(toastHeights, 0, toastHeights.Length);
        }

        for (var i = 0; i < Math.Min(entries.Length, MaxToasts); i++)
        {
            var entry = entries[entries.Length - 1 - i];
            var age = (float)(now - entry.Time).TotalSeconds;
            if (age >= ToastDuration) break;

            if (toastHeights[i] == 0f)
            {
                content.text = entry.Message;
                var measured = UiTheme.LogText.CalcHeight(content, width - padding.horizontal) + padding.vertical;
                toastHeights[i] = Mathf.Min(Mathf.Ceil(measured), UiTheme.Px(132f));
            }

            var enter = UiMotion.Enabled ? UiMotion.EaseOut(age / 0.22f) : 1f;
            var fade = UiMotion.Enabled ? Mathf.Clamp01((ToastDuration - age) / ToastFade) : 1f;
            var heat = UiMotion.Enabled ? Mathf.Clamp01(1f - age / NewLineGlow) : 0f;
            var height = toastHeights[i];
            var left = Mathf.Round(Screen.width - width - margin + UiTheme.Px(18f * (1f - enter)));
            var rect = new Rect(left, bottom - height, width, height);
            GUI.color = UiPalette.WithAlpha(previous, enter * fade);
            Surfaces.Shade(rect);
            Surfaces.Glass(rect);
            var bar = new Rect(left, rect.y, UiTheme.Px(3f), rect.height);
            var color = GetColor(entry.Level);
            if (entry.Level == LogLevel.Info) Surfaces.Iron(bar, 0.62f, 0f, heat * heat);
            else Surfaces.Fill(bar, color);
            Controls.DrawText(padding.Remove(rect), entry.Message, UiTheme.LogText, color);
            bottom = (int)rect.y - UiTheme.Px(8f);
        }

        GUI.color = previous;
    }

    private static Color GetColor(LogLevel level) => level switch
    {
        LogLevel.Error => UiPalette.Error,
        LogLevel.Warning => UiPalette.Warning,
        _ => UiPalette.Text
    };
}
