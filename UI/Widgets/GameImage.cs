using FairyGUI;
using UnityEngine;
using CinderiaPlugin.UI.Theme;

namespace CinderiaPlugin.UI.Widgets;

// 只引用贴图和采样区域，不读回像素，也不参与游戏资源的释放。
internal readonly struct GameImage
{
    private readonly float aspect;
    private readonly int size;

    private GameImage(Texture texture, Rect uv, float aspect, Color ink, int size = 0)
    {
        Texture = texture;
        Uv = uv;
        Ink = ink;
        this.aspect = aspect;
        this.size = size;
    }

    public Texture Texture { get; }
    public Rect Uv { get; }
    public Color Ink { get; }
    public bool Available => Texture;
    // 菜单自己的线性图标按颜色归类，辉光沿用线条的颜色。
    public bool IsGlyph => size > 0;

    // 游戏界面包里的图片。按资源名查当前语言包，避免持有已卸载的图集。
    public static GameImage FromPackage(string name)
    {
        var item = UIPackage.GetByName("UI")?.GetItemByName(name);
        if (!(item?.Load() is NTexture image) || image.rotated || image.width <= 1 || image.height <= 1) return default;

        var atlas = image.nativeTexture;
        return atlas && atlas.width > 1 && atlas.height > 1
            ? new GameImage(atlas, image.uvRect, (float)image.width / image.height, Color.white)
            : default;
    }

    public static GameImage FromSprite(Sprite sprite)
    {
        if (!sprite || (sprite.packed && sprite.packingMode == SpritePackingMode.Tight)) return default;
        var atlas = sprite.texture;
        if (!atlas) return default;

        // 同一张底图可能只用一部分；和游戏的 NTexture(Sprite) 一样取裁剪后的矩形。
        var part = sprite.textureRect;
        if (part.width <= 0f || part.height <= 0f) return default;
        var width = atlas.width;
        var height = atlas.height;
        if (width <= 0 || height <= 0) return default;
        var coords = new Rect(part.x / width, part.y / height, part.width / width, part.height / height);
        return new GameImage(atlas, coords, part.width / part.height, Color.white);
    }

    public static GameImage FromIcon(UiIcon icon, Color ink)
    {
        var atlas = UiTheme.LargeIcons;
        return new GameImage(atlas.Texture, IconAtlas.Region(icon), 1f, ink, atlas.Size);
    }

    // 保持比例放进给定区域，并居中对齐到整数像素。线性图标始终按原尺寸绘制。
    public Rect Fit(Rect bounds)
    {
        if (aspect <= 0f) return bounds;
        var width = size > 0 ? size : Mathf.Round(Mathf.Min(bounds.width, bounds.height * aspect));
        var height = size > 0 ? size : Mathf.Round(Mathf.Min(bounds.height, bounds.width / aspect));
        return new Rect(Mathf.Round(bounds.center.x - width / 2f), Mathf.Round(bounds.center.y - height / 2f), width, height);
    }

    // 从左上角开始取景，放大 zoom 倍后恰好填满区域。返回整张图片应当所在的位置。
    public Rect Cover(Rect bounds, float zoom)
    {
        var width = Mathf.Max(bounds.width, bounds.height * aspect) * zoom;
        return new Rect(bounds.x, bounds.y, width, width / aspect);
    }
}
