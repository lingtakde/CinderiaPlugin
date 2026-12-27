using System.Collections.Generic;
using UnityEngine;

namespace CinderiaPlugin.UI.Theme;

internal static class UiTextures
{
    private static readonly List<Texture2D> Scaled = new List<Texture2D>();
    private static readonly List<Texture2D> Shared = new List<Texture2D>();

    public static Texture2D Solid(Color color) => Create(new[] { color }, 1);

    public static Texture2D Frame(Color fill, Color line, int thickness)
    {
        var size = thickness * 2 + 1;
        var pixels = new Color[size * size];
        for (var i = 0; i < pixels.Length; i++) pixels[i] = line;
        pixels[pixels.Length / 2] = fill;
        return Create(pixels, size);
    }

    // 输入框只保留底线。多留一行底色给样式边框，拉伸时底线依然清晰。
    public static Texture2D Underline(Color fill, Color line, int thickness)
    {
        var pixels = new Color[thickness + 2];
        for (var i = 0; i < pixels.Length; i++) pixels[i] = i < thickness ? line : fill;
        return Create(pixels, 1);
    }

    public static Texture2D Create(Color[] pixels, int width)
    {
        var texture = NewTexture(width, pixels.Length / width, TextureFormat.RGBA32, FilterMode.Point, false);
        texture.SetPixels(pixels);
        texture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
        Scaled.Add(texture);
        return texture;
    }

    // 只存覆盖率的蒙版，在不同菜单缩放之间共用。
    public static Texture2D Mask(byte[] alpha, int width)
    {
        var texture = NewTexture(width, alpha.Length / width, TextureFormat.Alpha8, FilterMode.Bilinear, alpha.Length > 1);
        texture.SetPixelData(alpha, 0);
        texture.Apply(updateMipmaps: true, makeNoLongerReadable: true);
        Shared.Add(texture);
        return texture;
    }

    private static Texture2D NewTexture(int width, int height, TextureFormat format, FilterMode filter, bool mipmaps)
    {
        return new Texture2D(width, height, format, mipmaps)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = filter,
            // 样式只在原生层引用贴图，不加该标记会在切换场景时被当作无用资源回收。
            hideFlags = HideFlags.HideAndDontSave
        };
    }

    public static void ReleaseScaled() => Release(Scaled);

    public static void ReleaseAll()
    {
        Release(Scaled);
        Release(Shared);
    }

    private static void Release(List<Texture2D> textures)
    {
        foreach (var texture in textures)
        {
            Object.Destroy(texture);
        }

        textures.Clear();
    }
}
