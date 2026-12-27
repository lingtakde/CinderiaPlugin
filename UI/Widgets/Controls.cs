using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;
using CinderiaPlugin.Core.Logging;
using CinderiaPlugin.UI.Rendering;
using CinderiaPlugin.UI.Theme;

namespace CinderiaPlugin.UI.Widgets;

internal static class Controls
{
    private const float RowHeight = 34f;
    private const float ToggleHeight = 46f;
    private const float Gap = 8f;
    private const float FlashDuration = 0.6f;
    private const float KnobLift = 0.9f;
    private static readonly GUILayoutOption[] Stretch = { GUILayout.ExpandWidth(true) };
    private static readonly List<GUIContent> Contents = new List<GUIContent>();
    private static int contentIndex;

    // Unity 6 的字符串重载每次都会拼接零宽空格。按绘制顺序复用内容，容量只取决于一屏的文字数量。
    public static void BeginPaint() => contentIndex = 0;

    private static GUIContent Content(string text)
    {
        if (contentIndex == Contents.Count) Contents.Add(new GUIContent());
        var content = Contents[contentIndex++];
        content.text = text;
        return content;
    }

    private sealed class ControlState
    {
        public UiTween Motion;
        public double ClickedAt = double.NegativeInfinity;
    }

    // 每次事件都按相同顺序领取控件 ID，只有绘制时才读取动画状态。同名按钮互不影响。
    private static float Animate(int hint, float target, float seconds) => Animate(hint, target, seconds, out _);

    private static float Animate(int hint, float target, float seconds, out ControlState state)
    {
        var id = GUIUtility.GetControlID(hint, FocusType.Passive);
        state = null;
        if (Event.current.type == EventType.Layout) return target;

        state = (ControlState)GUIUtility.GetStateObject(typeof(ControlState), id);
        if (Event.current.type != EventType.Repaint) return target;
        // 输入自定义数值时，分段控件没有选中项，不能让指示条从控件外滑进来。
        if (target < 0f || state.Motion.Target < 0f) state.Motion.Snap(target);
        return state.Motion.To(target, seconds);
    }

    public static float Hover(Rect rect) => Hover(rect, out _);

    private static float Hover(Rect rect, out ControlState state) =>
        Animate(0, rect.Contains(Event.current.mousePosition) ? 1f : 0f, 0.12f, out state);

    // 点击后的余热，先亮后暗。
    private static float Flash(ControlState state)
    {
        if (!UiMotion.Enabled || state == null) return 0f;
        var remaining = 1f - (float)(UiMotion.Now - state.ClickedAt) / FlashDuration;
        return remaining > 0f ? remaining * remaining : 0f;
    }

    // 底板由样式绘制；边框上的光等内容画完再叠加，扫过时文字也会被照亮。
    public readonly struct PanelScope : IDisposable
    {
        public void Dispose()
        {
            GUILayout.EndVertical();
            if (Event.current.type == EventType.Repaint) Surfaces.Rim(GUILayoutUtility.GetLastRect());
        }
    }

    public static PanelScope Panel(params GUILayoutOption[] options)
    {
        GUILayout.BeginVertical(UiTheme.Card, options);
        return default;
    }

    public static PanelScope Card(string title, string hint = null, params GUILayoutOption[] options)
    {
        var scope = Card(title, out var header, options);
        if (hint != null) Label(header.Rest, hint, UiTheme.HintRight);
        return scope;
    }

    // header 是标题右侧的空间，可以放按钮。
    public static PanelScope Card(string title, out RowSlots header, params GUILayoutOption[] options)
    {
        var scope = Panel(options);
        var row = Row(46f);
        header = new RowSlots(row);
        Label(row, title, UiTheme.CardTitle);
        return scope;
    }

    public static void Space(float height = Gap) => GUILayout.Space(UiTheme.Px(height));

    public static void Hint(string text) => Label(Row(22f), text, UiTheme.Hint);

    public static bool Button(Rect rect, string label, ButtonStyle style = null)
    {
        style ??= UiTheme.Button;
        var clicked = Press(rect, out var hover, out var flash);
        if (Event.current.type != EventType.Repaint) return clicked;

        Surfaces.Iron(rect, style.Heat, hover, flash, style.Solid);
        DrawText(rect, label, style.Text, Color.Lerp(style.Normal, style.Hover, Mathf.Max(hover, flash)));
        return clicked;
    }

    // 可以保持按下的按钮，on 为真时一直烧红。
    public static bool ToggleButton(Rect rect, string label, bool on)
    {
        var clicked = Press(rect, out var hover, out var flash);
        var active = Animate(label.GetHashCode(), on ? 1f : 0f, 0.2f);
        if (Event.current.type != EventType.Repaint) return clicked;

        Surfaces.Iron(rect, 0.34f * active, hover, flash);
        DrawText(rect, label, UiTheme.SegmentText, Color.Lerp(UiPalette.TextMuted, UiPalette.OnAccent, Mathf.Max(hover, active)));
        return clicked;
    }

    private static bool Press(Rect rect, out float hover, out float flash)
    {
        hover = Hover(rect, out var state);
        var clicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
        if (clicked && state != null) state.ClickedAt = UiMotion.Now;
        // 按住时先升温，松开后再闪亮。
        var held = hover > 0f && GUIUtility.hotControl != 0 ? 0.35f : 0f;
        flash = Mathf.Max(Flash(state), held);
        return clicked;
    }

    public static void Toggle(string label, string hint, ConfigEntry<bool> entry, bool enabled = true) =>
        Toggle(Row(ToggleHeight), label, hint, entry, enabled);

    // enabled 为假时整行变暗，点击没有反应。
    public static void Toggle(Rect rect, string label, string hint, ConfigEntry<bool> entry, bool enabled = true)
    {
        var hover = Hover(rect, out var state);
        if (GUI.Button(rect, GUIContent.none, GUIStyle.none) && enabled)
        {
            entry.Value = !entry.Value;
            if (state != null) state.ClickedAt = UiMotion.Now;
            LogBus.Info($"{label}: {(entry.Value ? "开启" : "关闭")}");
        }

        var on = Animate(entry.GetHashCode(), entry.Value ? 1f : 0f, 0.18f);
        if (Event.current.type != EventType.Repaint) return;

        var previous = GUI.color;
        if (!enabled)
        {
            GUI.color = UiPalette.WithAlpha(previous, 0.4f);
            hover = 0f;
        }

        var pad = UiTheme.Px(10f);
        Surfaces.Fill(new Rect(rect.x - pad, rect.y, rect.width + pad * 2f, rect.height), UiPalette.WithAlpha(UiPalette.RowHover, hover));
        var track = new Rect(rect.xMax - UiTheme.Px(42f), Mathf.Round(rect.center.y - UiTheme.Px(10f)), UiTheme.Px(42f), UiTheme.Px(20f));
        // 并排放两个开关时，名称占的宽度随之缩小。
        var column = Mathf.Min(UiTheme.LabelColumn, Mathf.Round(rect.width * 0.28f));
        var caption = new Rect(rect.x, rect.y, column, rect.height);
        DrawText(caption, label, UiTheme.Label, Color.Lerp(UiPalette.Text, UiPalette.OnAccent, hover));
        Label(Rect.MinMaxRect(caption.xMax, rect.y, track.x - pad, rect.yMax), hint, UiTheme.Hint);

        // 打开后整条槽烧红，滑块推到右端并烧到白热。
        Surfaces.Fill(track, UiPalette.Well);
        Surfaces.Iron(track, 0.46f * on, 0f, 0.5f * Flash(state), 0f);
        var inset = UiTheme.Px(3f);
        var width = UiTheme.Px(16f);
        var knob = new Rect(Mathf.Round(Mathf.Lerp(track.x + inset, track.xMax - width - inset, on)),
            track.y + inset, width, track.height - 2f * inset);
        Surfaces.Iron(knob, 1.18f * on, 0.3f * hover, 0f, lift: KnobLift);
        GUI.color = previous;
    }

    // 等宽按钮网格，返回被点击按钮的序号，没有点击时返回 -1。
    public static int ButtonGrid(int columns, params string[] labels)
    {
        var clicked = -1;
        var area = Grid(columns, labels.Length, RowHeight);
        for (var i = 0; i < labels.Length; i++)
        {
            if (Button(Cell(area, columns, i, RowHeight), labels[i])) clicked = i;
        }

        return clicked;
    }

    // 图标在上、文字在下的按钮。
    public static bool IconButton(Rect rect, string label, in GameImage image, Color tint, bool selected = false)
    {
        var clicked = Press(rect, out var hover, out var flash);
        var active = Animate(label.GetHashCode(), selected ? 1f : 0f, 0.2f);
        if (Event.current.type != EventType.Repaint) return clicked;

        Surfaces.Iron(rect, 0.34f * active, hover, flash);
        var size = UiTheme.Px(38f);
        var lift = UiTheme.Px(2f) * hover;
        var box = new Rect(Mathf.Round(rect.center.x - size / 2f), Mathf.Round(rect.y + UiTheme.Px(9f) - lift), size, size);
        Surfaces.Icon(box, image, tint, Mathf.Max(hover, active), flash);
        var caption = new Rect(rect.x, rect.yMax - UiTheme.Px(27f), rect.width, UiTheme.Px(22f));
        DrawText(caption, label, UiTheme.SegmentText, Color.Lerp(UiPalette.TextMuted, UiPalette.OnAccent, Mathf.Max(hover, active)));
        return clicked;
    }

    public static Rect Grid(int columns, int count, float height)
    {
        var rows = (count + columns - 1) / columns;
        return GUILayoutUtility.GetRect(0f, rows * UiTheme.Px(height) + (rows - 1) * UiTheme.Px(Gap), Stretch);
    }

    public static Rect Cell(Rect area, int columns, int index, float height)
    {
        var gap = UiTheme.Px(Gap);
        var step = (area.width + gap) / columns;
        var x = Mathf.Round(index % columns * step);
        var right = Mathf.Round((index % columns + 1) * step) - gap;
        return new Rect(area.x + x, area.y + index / columns * (UiTheme.Px(height) + gap), right - x, UiTheme.Px(height));
    }

    // 左右两栏，中间留出和卡片内容一致的间距。
    public static (Rect Left, Rect Right) Halves(Rect row)
    {
        var width = Mathf.Floor((row.width - UiTheme.ColumnGap) / 2f);
        return (new Rect(row.x, row.y, width, row.height), new Rect(row.xMax - width, row.y, width, row.height));
    }

    public static int Segmented(int selected, params string[] labels) => Segmented(Row(36f), selected, labels);

    // 单选按钮组，返回当前选中的序号。没有选中时传 -1。
    public static int Segmented(Rect area, int selected, params string[] labels)
    {
        var step = area.width / labels.Length;
        var position = Animate(labels.GetHashCode(), selected, 0.2f);
        Surfaces.Fill(area, UiPalette.Well);
        if (selected >= 0)
        {
            var active = Rect.MinMaxRect(area.x + Mathf.Round(position * step), area.y,
                area.x + Mathf.Round((position + 1f) * step), area.yMax);
            Surfaces.Iron(active, 0.44f, 0f);
        }

        var result = selected;
        for (var i = 0; i < labels.Length; i++)
        {
            var cell = Rect.MinMaxRect(area.x + Mathf.Round(i * step), area.y,
                area.x + Mathf.Round((i + 1) * step), area.yMax);
            if (Press(cell, out var hover, out var flash)) result = i;
            if (Event.current.type != EventType.Repaint) continue;

            if (i != selected && hover > 0f) Surfaces.Iron(cell, 0f, hover, flash, 0f);
            // 指示块滑到哪一格，哪一格的文字就先亮起来。
            var near = Mathf.Clamp01(1f - Mathf.Abs(position - i));
            DrawText(cell, labels[i], UiTheme.SegmentText,
                Color.Lerp(UiPalette.TextMuted, UiPalette.OnAccent, Mathf.Max(hover, selected >= 0 ? near : 0f)));
        }

        return result;
    }

    // 带底框的数字输入框。确认新数值的那一次返回 true。
    public static bool NumberBox(Rect rect, string key, string shown, double value, out double result) =>
        TextFields.Number(rect, key, shown, value, UiTheme.NumberInput, out result);

    // 看起来和普通读数一样，指针移上去才露出底框，点击后可以直接输入。
    public static bool Readout(Rect rect, string key, string shown, double value, Color color, out double result)
    {
        // 文字右缘留在原处，底框向外多出一点。
        rect.xMax += UiTheme.Readout.padding.right;
        var hover = Hover(rect);
        if (hover > 0f)
        {
            var line = UiTheme.LineWidth;
            Surfaces.Fill(rect, UiPalette.WithAlpha(UiPalette.Well, hover));
            Surfaces.Fill(new Rect(rect.x, rect.yMax - line, rect.width, line), UiPalette.WithAlpha(UiPalette.ThumbHover, hover));
        }

        var previous = GUI.contentColor;
        GUI.contentColor = previous * color;
        var changed = TextFields.Number(rect, key, shown, value, UiTheme.Readout, out result);
        GUI.contentColor = previous;
        return changed;
    }

    // 减号、可输入的数字和加号。
    public static int Stepper(Rect rect, string key, int value, int min, int max)
    {
        var size = UiTheme.Px(30f);
        var minus = new Rect(rect.x, rect.y, size, rect.height);
        var plus = new Rect(rect.xMax - size, rect.y, size, rect.height);
        if (NumberBox(Rect.MinMaxRect(minus.xMax, rect.y, plus.x, rect.yMax), key, value.ToString(), value, out var typed))
        {
            value = NumberText.ToInt(typed);
        }

        if (Button(minus, "−")) value--;
        if (Button(plus, "+")) value++;
        return Mathf.Clamp(value, min, max);
    }

    public static float Slider(string label, float value, float min, float max, string valueText)
    {
        var rect = Row(ToggleHeight);
        Label(new Rect(rect.x, rect.y, UiTheme.LabelColumn, rect.height), label, UiTheme.Label);
        rect.xMin += UiTheme.LabelColumn;
        return Slider(rect, label, value, min, max, valueText);
    }

    // 滑杆和右侧的读数，读数可以点击后直接输入。
    public static float Slider(Rect rect, string key, float value, float min, float max, string valueText)
    {
        var slots = new RowSlots(rect);
        var readout = slots.Take(64f, 32f, 12f);
        if (Readout(readout, key, valueText, value, UiPalette.Text, out var typed)) value = Mathf.Clamp((float)typed, min, max);

        var thumb = UiTheme.SliderThumb;
        var slider = slots.Rest;
        slider.y = Mathf.Round(slider.center.y - thumb.fixedHeight / 2f);
        slider.height = thumb.fixedHeight;
        var hover = Hover(slider);
        if (Event.current.type == EventType.Repaint)
        {
            var height = UiTheme.Px(6f);
            var track = new Rect(slider.x, Mathf.Round(slider.center.y - height / 2f), slider.width, height);
            var x = Mathf.Round(Mathf.InverseLerp(min, max, value) * (slider.width - thumb.fixedWidth));
            var ratio = (x + thumb.fixedWidth / 2f) / slider.width;
            Surfaces.Fluid(track, ratio, ratio, UiPalette.Heat, UiPalette.HeatDeep, calm: true);
            Surfaces.Iron(new Rect(slider.x + x, slider.y, thumb.fixedWidth, thumb.fixedHeight), 1.05f, 0f, 0.35f * hover);
        }

        return GUI.HorizontalSlider(slider, value, min, max, GUIStyle.none, thumb);
    }

    // 显示当前快捷键，点击后按下新的键即可更换。
    public static void KeyBinding(Rect rect, ConfigEntry<KeyCode> entry)
    {
        var isWaiting = TextFields.CaptureKey(entry, out var key);
        if (key != KeyCode.None && key != entry.Value)
        {
            entry.Value = key;
            LogBus.Info($"快捷键已改为 {key}");
        }

        if (Button(rect, isWaiting ? "按新的键" : entry.Value.ToString(), isWaiting ? UiTheme.DangerButton : UiTheme.KeyButton))
        {
            TextFields.StartCapture(entry);
        }
    }

    public static void ProgressBar(Rect rect, string label, GameImage icon, float value, float max, Color tint, Color deep)
    {
        var ratio = max > 0f ? Mathf.Clamp01(value / max) : 0f;
        var fill = Animate(label.GetHashCode(), ratio, 0.45f);
        if (Event.current.type != EventType.Repaint) return;

        // 消耗时液面立即回落，留下短暂的残影；恢复时液面自己涨上去。数值始终显示当前读数。
        var bar = new Rect(rect.x, rect.y + UiTheme.Px(40f), rect.width, UiTheme.Px(12f));
        Surfaces.Fluid(bar, Mathf.Min(fill, ratio), fill, tint, deep, 4);
        var text = new Rect(rect.x, rect.y + UiTheme.Px(4f), rect.width, UiTheme.Px(30f));
        Label(text, $"{value:F0} / {max:F0}", UiTheme.BarText);
        if (icon.Available)
        {
            var size = UiTheme.Px(26f);
            Surfaces.Icon(new Rect(text.x - UiTheme.Px(2f), Mathf.Round(text.center.y - size / 2f), size, size), icon, tint, 0f);
            text.xMin += size + UiTheme.Px(6f);
        }

        Label(text, label, UiTheme.Label);
    }

    public static void Label(Rect rect, string text, GUIStyle style)
    {
        if (Event.current.type == EventType.Repaint) GUI.Label(rect, Content(text), style);
    }

    // 两段文字前后相接，各用各的样式。
    public static void LabelPair(Rect rect, string first, GUIStyle firstStyle, string second, GUIStyle secondStyle)
    {
        if (Event.current.type != EventType.Repaint) return;

        var width = Mathf.Min(TextWidth(first, firstStyle), rect.width);
        Label(new Rect(rect.x, rect.y, width, rect.height), first, firstStyle);
        rect.xMin += width + UiTheme.Px(10f);
        if (second.Length > 0 && rect.width > 0f) Label(rect, second, secondStyle);
    }

    // 自动换行的说明，放不下时改用小一号的字。
    public static void Paragraph(Rect rect, string text)
    {
        if (Event.current.type != EventType.Repaint || text.Length == 0) return;
        var fits = UiTheme.Note.CalcHeight(Content(text), rect.width) <= rect.height;
        Label(rect, text, fits ? UiTheme.Note : UiTheme.SmallNote);
    }

    public static float TextWidth(string text, GUIStyle style) => Mathf.Ceil(style.CalcSize(Content(text)).x);

    public static void DrawText(Rect rect, string text, GUIStyle style, Color color)
    {
        if (Event.current.type != EventType.Repaint) return;

        var previous = GUI.contentColor;
        GUI.contentColor = previous * color;
        style.Draw(rect, Content(text), false, false, false, false);
        GUI.contentColor = previous;
    }

    public static Rect Row(float height) => GUILayoutUtility.GetRect(0f, UiTheme.Px(height), Stretch);
}
