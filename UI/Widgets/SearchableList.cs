using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using CinderiaPlugin.UI.Rendering;
using CinderiaPlugin.UI.Theme;

namespace CinderiaPlugin.UI.Widgets;

// 带搜索的双列列表。单击选中一项，在下方的操作条里查看说明和操作；双击等同于操作条最右边的按钮。
internal sealed class SearchableList<T> where T : class
{
    private const int Columns = 2;
    private const float RowHeight = 38f;
    private const float IconRowHeight = 58f;
    private const float BarHeight = 50f;
    private const float DetailedBarHeight = 86f;
    private const float DoubleClickInterval = 0.4f;
    private const float AcquireFlash = 0.7f;
    private static readonly GUILayoutOption[] Fill = { GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true) };

    private readonly Func<T, string> labelSelector;
    private readonly Func<T, string> detailSelector;
    private readonly Action<T> onActivate;
    private readonly SmoothScroll scroll = new SmoothScroll();
    private readonly List<int> matches = new List<int>();

    private IReadOnlyList<T> source = Array.Empty<T>();
    private (string Label, string Detail, string Glyph)[] texts = Array.Empty<(string, string, string)>();
    private GameImage[] images = Array.Empty<GameImage>();
    private int appliedScope;
    private string appliedSearch;
    private string searchText = "";
    private string countLabel;
    private int hoverRow = -1;
    private UiTween hover;
    private float lastClickTime;
    private T lastClickedItem;
    private T selectedItem;
    private T activatedItem;
    private double activatedAt;
    private T shownItem;
    private string shownLabel;
    private string shownNote;
    private string shownDescription;
    private GameImage shownImage;

    // onActivate 为空时双击没有作用，操作条里也没有主按钮。
    public SearchableList(Func<T, string> labelSelector, Func<T, string> detailSelector, Action<T> onActivate = null)
    {
        this.labelSelector = labelSelector;
        this.detailSelector = detailSelector;
        this.onActivate = onActivate;
    }

    public delegate void ToolDrawer(ref RowSlots slots);

    public delegate void ActionDrawer(ref RowSlots slots, T item);

    // 主按钮上的字，例如“获取”。
    public string ActionLabel { get; set; }

    // 大于 1 时，主按钮旁边可以调整一次处理几个。
    public int MaxCount { get; set; } = 1;

    // 选中别的条目后回到 1。
    public int Count { get; private set; } = 1;

    // 没有选中任何一项时，操作条里的提示。
    public string Prompt { get; set; }

    public Func<T, bool> Filter { get; set; }

    public string SearchHint { get; set; } = "搜索名称或编号";

    // 没有搜索却一项都没有时的说明。
    public string EmptyHint { get; set; }

    // 当前列出的条目。
    public IEnumerable<T> Results => matches.Select(index => source[index]);

    // 返回空图片时，格子里改写名称的第一个字。
    public Func<T, GameImage> Icon { get; set; }

    public Func<T, string> Identifier { get; set; }

    public Func<T, Color> Tint { get; set; }

    // 值得强调的条目，图标上会一直有流光。
    public Func<T, bool> Precious { get; set; }

    // 行右侧随时变化的文字，例如已有的数量。每次绘制都会读取，返回空字符串时不显示。
    public Func<T, string> Badge { get; set; }

    public Func<T, string> Describe { get; set; }

    // 搜索框右边和主按钮左边的附加控件，从右往左摆放。
    public ToolDrawer Tools { get; set; }

    public ActionDrawer Actions { get; set; }

    public void DrawFiltered(IReadOnlyList<T> items, ref int selected, string[] labels, int scope = 0)
    {
        using (Controls.Panel(Fill))
        {
            Controls.Space(14f);
            selected = Controls.Segmented(selected, labels);
            Controls.Space(12f);
            Draw(items, (selected, scope).GetHashCode());
        }
    }

    // scope 概括了 Filter 依赖的条件，变化时重新筛选，否则沿用上次的结果。
    public void Draw(IReadOnlyList<T> items, int scope = 0)
    {
        DrawToolbar(items, scope);
        var area = GUILayoutUtility.GetRect(0f, UiTheme.Px(120f), Fill);
        var bar = area;
        bar.yMin = area.yMax - UiTheme.Px(Describe == null ? BarHeight : DetailedBarHeight);
        area.yMax = bar.y;
        bar.yMin = DrawList(area);
        DrawBar(bar);
    }

    private void DrawToolbar(IReadOnlyList<T> items, int scope)
    {
        var slots = new RowSlots(Controls.Row(34f));
        var count = slots.Take(104f, 0f);
        Tools?.Invoke(ref slots);
        if (Controls.Button(slots.Take(60f), "清除", UiTheme.Button)) searchText = "";
        searchText = TextFields.Live(slots.Rest, "搜索", searchText, SearchHint, out var confirmed);
        RefreshMatches(items, scope);
        // 搜索后按回车直接选中第一项。
        if (confirmed && matches.Count > 0) Select(source[matches[0]]);
        Controls.Label(count, countLabel, UiTheme.HintRight);
        Controls.Space(12f);
    }

    // 返回列表的下边缘。列表只取整行，余下的几个像素归操作条。
    private float DrawList(Rect area)
    {
        Surfaces.Fill(new Rect(area.x, area.y, area.width, UiTheme.LineWidth), UiPalette.Divider);
        area.yMin += UiTheme.LineWidth;
        if (matches.Count == 0)
        {
            var hint = searchText.Length == 0 ? EmptyHint : null;
            Controls.Label(area, hint ?? (source.Count == 0 ? "暂无数据，进入游戏后再试" : "没有匹配的结果"), UiTheme.HintCenter);
        }

        var rowHeight = UiTheme.Px(Icon == null ? RowHeight : IconRowHeight);
        // 一屏取整行，避免首次打开时只露出下一排图标的上沿。
        if (area.height >= rowHeight * 2)
        {
            var rows = Mathf.RoundToInt(area.height / rowHeight);
            rowHeight = Mathf.FloorToInt(area.height / rows);
            area.height = rowHeight * rows;
        }

        var contentHeight = (matches.Count + Columns - 1) / Columns * rowHeight;
        var width = Mathf.Max(0f, area.width - (contentHeight > area.height ? UiTheme.ScrollbarWidth : 0));
        var cellWidth = Mathf.Floor((width - UiTheme.Px(16f)) / Columns);
        var content = new Rect(0f, 0f, width, contentHeight);
        var current = Event.current;
        var offset = scroll.Begin(area, content);
        var index = -1;
        var mouse = current.mousePosition;
        if (scroll.PointerInside && content.Contains(mouse))
        {
            var first = (int)(mouse.y / rowHeight) * Columns;
            if (mouse.x < cellWidth) index = first;
            else if (mouse.x >= width - cellWidth) index = first + 1;
            if (index >= matches.Count) index = -1;
        }

        if (current.type == EventType.Repaint)
        {
            DrawRows(Mathf.Round(offset), area.height, width, rowHeight, cellWidth, index);
        }
        else if (index >= 0 && current.type == EventType.MouseDown && current.button == 0)
        {
            current.Use();
            HandleClick(source[matches[index]]);
        }

        scroll.End();
        return area.yMax;
    }

    // 行不使用 GUILayout，数量变化不会造成 Layout 与 Repaint 不一致，因此可以只画可见的部分。
    private void DrawRows(float offset, float viewHeight, float width, float rowHeight, float cellWidth, int hovered)
    {
        if (hovered >= 0 && hovered != hoverRow)
        {
            hoverRow = hovered;
            hover.Snap(0.4f);
        }

        var highlight = hover.To(hovered >= 0 ? 1f : 0f, 0.11f);
        var first = Mathf.Max((int)(offset / rowHeight), 0) * Columns;
        var end = Mathf.Min(Mathf.CeilToInt((offset + viewHeight) / rowHeight) * Columns, matches.Count);
        for (var i = first; i < end; i++)
        {
            var x = i % Columns == 0 ? 0f : width - cellWidth;
            var row = new Rect(x, i / Columns * rowHeight, cellWidth, rowHeight);
            DrawRow(matches[i], row, i == hoverRow ? highlight : 0f);
        }
    }

    private void DrawRow(int index, Rect row, float highlight)
    {
        var item = source[index];
        var chosen = ReferenceEquals(item, selectedItem) ? 1f : 0f;
        var flash = ReferenceEquals(item, activatedItem) && UiMotion.Enabled
            ? Mathf.Clamp01(1f - (float)(UiMotion.Now - activatedAt) / AcquireFlash)
            : 0f;
        Surfaces.Fill(new Rect(row.x, row.yMax - UiTheme.LineWidth, row.width, UiTheme.LineWidth), UiPalette.Divider);
        if (highlight > 0f || chosen > 0f) Surfaces.Iron(row, 0.30f * chosen, highlight, flash * flash, 0f, fade: true);

        var (label, detail, glyph) = GetText(index);
        var bright = Mathf.Max(highlight, chosen);
        var color = Color.Lerp(UiPalette.Text, UiPalette.OnAccent, bright);
        var badge = Badge?.Invoke(item) ?? "";
        var left = row.x + UiTheme.Px(10f);
        var right = row.xMax - UiTheme.Px(10f);
        if (Icon == null)
        {
            var side = badge.Length > 0 ? badge : detail;
            var split = side.Length == 0 ? right : Mathf.Round(Mathf.Lerp(left, right, 0.62f));
            Controls.DrawText(Rect.MinMaxRect(left, row.y, split, row.yMax), label, UiTheme.ListText, color);
            if (side.Length == 0) return;
            var ink = Color.Lerp(Tint?.Invoke(item) ?? UiPalette.TextMuted, UiPalette.OnAccent, bright);
            Controls.DrawText(Rect.MinMaxRect(split, row.y, right, row.yMax), side, UiTheme.ListValue, ink);
            return;
        }

        var size = UiTheme.Px(42f);
        var frame = new Rect(left, Mathf.Round(row.center.y - size / 2f), size, size);
        DrawTile(frame, item, GetIcon(index, item), glyph, highlight, chosen, flash);

        left = frame.xMax + UiTheme.Px(12f);
        var text = Rect.MinMaxRect(left, row.y, right, row.yMax);
        if (detail.Length > 0)
        {
            text.yMax = row.center.y + UiTheme.Px(5f);
            var info = Rect.MinMaxRect(left, row.center.y - UiTheme.Px(5f), right, row.yMax);
            var faint = Color.Lerp(UiPalette.TextFaint, UiPalette.AccentText, chosen);
            Controls.DrawText(info, detail, UiTheme.ListDetail, Color.Lerp(faint, UiPalette.OnAccent, flash * 2f));
        }

        if (badge.Length > 0)
        {
            Controls.DrawText(text, badge, UiTheme.ListBadge, Color.Lerp(UiPalette.AccentText, UiPalette.OnAccent, bright));
            text.xMax -= UiTheme.Px(78f);
        }

        Controls.DrawText(text, label, UiTheme.ListText, color);
    }

    private void DrawTile(Rect frame, T item, in GameImage image, string glyph, float highlight, float chosen, float flash)
    {
        var tint = Tint?.Invoke(item) ?? (image.IsGlyph ? image.Ink : UiPalette.AccentHover);
        Surfaces.Tile(frame, image, tint, highlight, chosen, flash, Precious != null && Precious(item) ? 1f : 0f);
        if (image.Available) return;
        Controls.DrawText(frame, glyph, UiTheme.Glyph, Color.Lerp(UiPalette.TextFaint, UiPalette.OnAccent, Mathf.Max(highlight, chosen)));
    }

    // 显示的条目在 Layout 时锁定，操作条里的控件数量在一轮事件中保持不变。
    private void DrawBar(Rect bar)
    {
        if (Event.current.type == EventType.Layout && !ReferenceEquals(shownItem, selectedItem)) Show(selectedItem);

        // 和最后一行的底线重合，不会并排出现两条线。
        Surfaces.Fill(new Rect(bar.x, bar.y - UiTheme.LineWidth, bar.width, UiTheme.LineWidth), UiPalette.Divider);
        if (shownItem == null)
        {
            Controls.Label(bar, Prompt ?? $"单击查看{(Describe == null ? "" : "说明和")}操作，双击直接{ActionLabel}", UiTheme.HintCenter);
            return;
        }

        var line = new Rect(bar.x + UiTheme.Px(10f), bar.y + UiTheme.Px(12f), bar.width - UiTheme.Px(10f), UiTheme.Px(34f));
        if (Icon != null)
        {
            var size = UiTheme.Px(Describe == null ? 34f : 42f);
            if (!shownImage.Available) shownImage = Icon(shownItem);
            DrawTile(new Rect(line.x, line.y, size, size), shownItem, shownImage, shownLabel.Substring(0, Math.Min(shownLabel.Length, 1)), 0f, 0f, 0f);
            line.xMin += size + UiTheme.Px(12f);
        }

        var slots = new RowSlots(line);
        if (ActionLabel != null && Controls.Button(slots.Take(76f), ActionLabel, UiTheme.PrimaryButton)) Activate(shownItem);
        if (MaxCount > 1) Count = Controls.Stepper(slots.Take(118f), "数量", Count, 1, MaxCount);
        Actions?.Invoke(ref slots, shownItem);
        Controls.LabelPair(slots.Rest, shownLabel, UiTheme.CardTitle, shownNote, UiTheme.Hint);
        if (Describe != null)
        {
            // 最长的说明有三行，会用到卡片底部的留白。
            Controls.Paragraph(Rect.MinMaxRect(line.x, line.yMax + UiTheme.Px(3f), bar.xMax, bar.yMax + UiTheme.Px(12f)), shownDescription);
        }
    }

    private void Show(T item)
    {
        shownItem = item;
        shownImage = default;
        if (item == null) return;

        shownLabel = labelSelector(item) ?? "";
        shownNote = Identifier?.Invoke(item) ?? detailSelector?.Invoke(item) ?? "";
        if (shownNote == shownLabel) shownNote = "";
        shownDescription = Describe?.Invoke(item) ?? "";
    }

    // 图标和文字都按原表下标索引。未预载或切场景时失效的图标在下一帧重试。
    private GameImage GetIcon(int index, T item)
    {
        ref var image = ref images[index];
        if (!image.Available) image = Icon(item);
        return image;
    }

    // 只在首次显示或搜索到一行时生成文字，避免每帧拼接编号和详情。
    private (string Label, string Detail, string Glyph) GetText(int index)
    {
        if (texts[index].Label == null)
        {
            var item = source[index];
            var label = labelSelector(item) ?? "";
            var detail = detailSelector?.Invoke(item) ?? "";
            texts[index] = (label, label == detail ? "" : detail, label.Length > 0 ? label.Substring(0, 1) : "");
        }

        return texts[index];
    }

    // 数据变化时会换成新数组。这时保留滚动位置和仍然存在的选中项，移除一项后可以接着操作下一项。
    private void RefreshMatches(IReadOnlyList<T> items, int scope)
    {
        var reloaded = !ReferenceEquals(source, items);
        var refiltered = appliedSearch != searchText || appliedScope != scope;
        if (!reloaded && !refiltered) return;

        if (reloaded)
        {
            source = items;
            texts = new (string, string, string)[items.Count];
            if (Icon != null) images = new GameImage[items.Count];
            if (selectedItem != null && !items.Contains(selectedItem)) selectedItem = null;
        }

        if (refiltered)
        {
            appliedSearch = searchText;
            appliedScope = scope;
            scroll.Reset();
        }

        lastClickedItem = null;
        hoverRow = -1;
        matches.Clear();
        for (var i = 0; i < items.Count; i++)
        {
            if (Filter != null && !Filter(items[i])) continue;
            if (searchText.Length > 0)
            {
                var (label, detail, _) = GetText(i);
                if (!Contains(label) && !Contains(detail) && !Contains(Identifier?.Invoke(items[i]))) continue;
            }

            matches.Add(i);
        }

        countLabel = $"{matches.Count} / {items.Count} 项";
    }

    private bool Contains(string text) => text?.IndexOf(searchText, StringComparison.OrdinalIgnoreCase) >= 0;

    private void Select(T item)
    {
        if (!ReferenceEquals(item, selectedItem)) Count = 1;
        selectedItem = item;
    }

    private void HandleClick(T item)
    {
        var now = Time.realtimeSinceStartup;
        Select(item);
        if (onActivate != null && ReferenceEquals(lastClickedItem, item) && now - lastClickTime < DoubleClickInterval)
        {
            lastClickedItem = null;
            Activate(item);
            return;
        }

        lastClickTime = now;
        lastClickedItem = item;
    }

    private void Activate(T item)
    {
        activatedItem = item;
        activatedAt = UiMotion.Now;
        onActivate(item);
    }
}
