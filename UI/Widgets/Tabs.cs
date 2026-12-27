using UnityEngine;

namespace CinderiaPlugin.UI.Widgets;

// 页面顶部的标签。切换会改变控件数量，因此等到下一次 Layout 再生效。
internal sealed class Tabs
{
    private readonly string[] labels;
    private int requested;

    public Tabs(params string[] labels) => this.labels = labels;

    public int Current { get; private set; }

    public void Draw()
    {
        requested = Controls.Segmented(requested, labels);
        if (Event.current.type == EventType.Layout) Current = requested;
        Controls.Space(12f);
    }
}
