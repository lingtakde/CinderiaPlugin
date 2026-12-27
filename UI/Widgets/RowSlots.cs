using UnityEngine;
using CinderiaPlugin.UI.Theme;

namespace CinderiaPlugin.UI.Widgets;

// 把一行从右往左切成若干格，用来摆放按钮，剩下的留给左边的文字。
internal struct RowSlots
{
    public RowSlots(Rect row) => Rest = row;

    public Rect Rest { get; private set; }

    // height 为 0 时与整行等高，否则在行内垂直居中。
    public Rect Take(float width, float height = 0f, float gap = 8f)
    {
        var rest = Rest;
        var size = UiTheme.Px(width);
        var slot = new Rect(rest.xMax - size, rest.y, size, rest.height);
        rest.xMax = slot.x - UiTheme.Px(gap);
        Rest = rest;
        if (height <= 0f) return slot;

        var tall = UiTheme.Px(height);
        return new Rect(slot.x, Mathf.Round(slot.center.y - tall / 2f), slot.width, tall);
    }
}
