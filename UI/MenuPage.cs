namespace CinderiaPlugin.UI;

internal abstract class MenuPage
{
    public abstract string Title { get; }

    public abstract string Description { get; }

    // 页面占满内容区，不整页滚动。内容较多时分成标签或使用列表。
    public abstract void Draw();
}
