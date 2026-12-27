using UnityEngine;

namespace CinderiaPlugin.UI.Theme;

internal enum UiIcon
{
    User, Sword, Backpack, Pin, Flag, Box, Gem, Bolt, Shield, Skull, Eye, Sparkles,
    Dagger, Chevrons, Wind, Target, Impact, Armor, Dodge, Drop, Arrow, Dash,
    Flame, Snow, Clock, Home, Ban,
    Count
}

// 按菜单的实际像素尺寸生成一张白色图集，悬停和选中只改变绘制颜色。
internal sealed class IconAtlas
{
    private const float CellWidth = 1f / (int)UiIcon.Count;
    public Texture2D Texture { get; }
    public int Size { get; }

    public static Rect Region(UiIcon icon) => new Rect((int)icon * CellWidth, 0f, CellWidth, 1f);

    public void Draw(Rect rect, UiIcon icon, Color tint)
    {
        var previous = GUI.color;
        GUI.color = previous * tint;
        GUI.DrawTextureWithTexCoords(rect, Texture, Region(icon));
        GUI.color = previous;
    }

    public IconAtlas(int size)
    {
        Size = size;
        var width = size * (int)UiIcon.Count;
        var pixels = new Color[width * size];
        // 图形按 24 × 24 的网格设计，线宽为两个网格单位，小尺寸下至少保留一个像素。
        var scale = size / 24f;
        var edge = Mathf.Max(0.5f, scale) + 0.5f;

        Circle(UiIcon.User, 12, 7, 4);
        Path(UiIcon.User, 4, 21, 4, 19, 4.5f, 17, 6, 15.5f, 8, 15, 16, 15, 18, 15.5f, 19.5f, 17, 20, 19, 20, 21);

        Path(UiIcon.Sword, 7, 13, 16, 4, 21, 3, 20, 8, 11, 17);
        Path(UiIcon.Sword, 5, 11, 13, 19);
        Path(UiIcon.Sword, 9, 15, 4, 20);
        Path(UiIcon.Sword, 3, 19, 5, 21);

        Path(UiIcon.Backpack, 9, 6, 9, 4, 10, 3, 14, 3, 15, 4, 15, 6);
        Path(UiIcon.Backpack, 8, 6, 16, 6, 19, 7, 20, 10, 20, 20, 19, 21, 5, 21, 4, 20, 4, 10, 5, 7, 8, 6);
        Path(UiIcon.Backpack, 8, 21, 8, 14, 16, 14, 16, 21);
        Path(UiIcon.Backpack, 10, 10, 14, 10);

        Path(UiIcon.Pin, 12, 22, 9, 19, 6, 15, 4.5f, 12, 4, 10, 4.6f, 7, 6.4f, 4.5f, 9, 3, 12, 2.5f,
            15, 3, 17.6f, 4.5f, 19.4f, 7, 20, 10, 19.5f, 12, 18, 15, 15, 19, 12, 22);
        Circle(UiIcon.Pin, 12, 10, 2.75f);

        Path(UiIcon.Flag, 5, 21, 5, 3, 21, 3, 17, 8, 21, 13, 5, 13);

        Path(UiIcon.Box, 12, 2, 21, 7, 21, 17, 12, 22, 3, 17, 3, 7, 12, 2);
        Path(UiIcon.Box, 3, 7, 12, 12, 21, 7);
        Path(UiIcon.Box, 12, 12, 12, 22);

        Path(UiIcon.Gem, 12, 2, 20, 12, 12, 22, 4, 12, 12, 2);
        Path(UiIcon.Gem, 12, 8, 15, 12, 12, 16, 9, 12, 12, 8);

        Path(UiIcon.Bolt, 14, 2, 4, 14, 11, 14, 10, 22, 20, 10, 13, 10, 14, 2);

        Path(UiIcon.Shield, 12, 2, 20, 5, 20, 11, 19, 15, 16.5f, 18, 12, 21.5f, 7.5f, 18, 5, 15, 4, 11, 4, 5, 12, 2);
        Path(UiIcon.Shield, 12, 8, 12, 14);
        Path(UiIcon.Shield, 9, 11, 15, 11);

        Path(UiIcon.Skull, 8, 21, 8, 17, 5, 16, 3, 13, 3, 9, 4, 6, 6, 4, 9, 3,
            15, 3, 18, 4, 20, 6, 21, 9, 21, 13, 19, 16, 16, 17, 16, 21, 8, 21);
        Circle(UiIcon.Skull, 8.5f, 11, 1);
        Circle(UiIcon.Skull, 15.5f, 11, 1);
        Path(UiIcon.Skull, 12, 18, 12, 21);

        Path(UiIcon.Eye, 2, 12, 4, 9, 6.5f, 7, 9, 5.5f, 12, 5, 15, 5.5f, 17.5f, 7, 20, 9, 22, 12,
            20, 15, 17.5f, 17, 15, 18.5f, 12, 19, 9, 18.5f, 6.5f, 17, 4, 15, 2, 12);
        Circle(UiIcon.Eye, 12, 12, 3);

        Path(UiIcon.Sparkles, 10, 5, 12, 11, 18, 13, 12, 15, 10, 21, 8, 15, 2, 13, 8, 11, 10, 5);
        Path(UiIcon.Sparkles, 19, 2, 19, 8);
        Path(UiIcon.Sparkles, 16, 5, 22, 5);
        Path(UiIcon.Sparkles, 19, 18, 19, 22);
        Path(UiIcon.Sparkles, 17, 20, 21, 20);

        Path(UiIcon.Dagger, 12, 2, 15, 6, 15, 14, 9, 14, 9, 6, 12, 2);
        Path(UiIcon.Dagger, 5.5f, 14, 18.5f, 14);
        Path(UiIcon.Dagger, 12, 14, 12, 21.5f);

        Path(UiIcon.Chevrons, 4, 5, 11, 12, 4, 19);
        Path(UiIcon.Chevrons, 12.5f, 5, 19.5f, 12, 12.5f, 19);

        Path(UiIcon.Wind, 2, 8, 14, 8, 16.4f, 7, 17, 5, 15.6f, 3.2f, 13.4f, 3.4f);
        Path(UiIcon.Wind, 2, 12, 18.6f, 12, 21.2f, 13, 22, 15.3f, 20.6f, 17.5f, 18, 17.6f);
        Path(UiIcon.Wind, 2, 16, 11, 16, 13.2f, 17, 13.8f, 19, 12.4f, 20.8f, 10.2f, 20.6f);

        Circle(UiIcon.Target, 12, 12, 7.5f);
        Circle(UiIcon.Target, 12, 12, 0.6f);
        Path(UiIcon.Target, 12, 1.5f, 12, 6);
        Path(UiIcon.Target, 12, 18, 12, 22.5f);
        Path(UiIcon.Target, 1.5f, 12, 6, 12);
        Path(UiIcon.Target, 18, 12, 22.5f, 12);

        Path(UiIcon.Impact, 12, 1.5f, 14.4f, 7.2f, 20, 4, 17.4f, 9.6f, 22.5f, 12, 17.4f, 14.4f, 20, 20, 14.4f, 16.8f,
            12, 22.5f, 9.6f, 16.8f, 4, 20, 6.6f, 14.4f, 1.5f, 12, 6.6f, 9.6f, 4, 4, 9.6f, 7.2f, 12, 1.5f);

        Path(UiIcon.Armor, 12, 2, 20, 5, 20, 11, 19, 15, 16.5f, 18, 12, 21.5f, 7.5f, 18, 5, 15, 4, 11, 4, 5, 12, 2);
        Path(UiIcon.Armor, 12, 6, 12, 17);

        Path(UiIcon.Dodge, 3, 19, 8, 18.4f, 11, 15, 12.6f, 9, 15.6f, 5.8f, 20.5f, 5.2f);
        Path(UiIcon.Dodge, 17, 2, 20.8f, 5.2f, 17, 8.6f);
        Circle(UiIcon.Dodge, 5.5f, 8, 2.4f);

        Path(UiIcon.Drop, 12, 2, 16.6f, 8, 18.8f, 12.6f, 18.4f, 16.6f, 15.8f, 20.2f, 12, 21.6f, 8.2f, 20.2f, 5.6f, 16.6f,
            5.2f, 12.6f, 7.4f, 8, 12, 2);
        Path(UiIcon.Drop, 9, 14.6f, 10, 17, 12, 18);

        Path(UiIcon.Arrow, 3, 21, 21, 3);
        Path(UiIcon.Arrow, 12.5f, 3, 21, 3, 21, 11.5f);
        Path(UiIcon.Arrow, 3, 15.5f, 3, 21, 8.5f, 21);

        Path(UiIcon.Dash, 5, 12, 12, 5, 19, 12);
        Path(UiIcon.Dash, 5, 19, 12, 12, 19, 19);

        Path(UiIcon.Flame, 12, 2, 13.4f, 6, 17, 9.4f, 19, 13.4f, 18.6f, 17, 16.4f, 20, 12, 21.8f, 7.6f, 20, 5.4f, 17, 5, 13.6f,
            6.6f, 10, 8.4f, 12, 9.6f, 8, 12, 2);
        Path(UiIcon.Flame, 12, 21.8f, 9.8f, 19, 10.2f, 16.4f, 12, 13.6f, 13.8f, 16.4f, 14.2f, 19, 12, 21.8f);

        Path(UiIcon.Snow, 12, 2, 12, 22);
        Path(UiIcon.Snow, 3.3f, 7, 20.7f, 17);
        Path(UiIcon.Snow, 3.3f, 17, 20.7f, 7);
        Path(UiIcon.Snow, 9, 3.6f, 12, 6.4f, 15, 3.6f);
        Path(UiIcon.Snow, 9, 20.4f, 12, 17.6f, 15, 20.4f);

        Circle(UiIcon.Clock, 12, 12, 9.5f);
        Path(UiIcon.Clock, 12, 6, 12, 12, 16.4f, 14.4f);

        Path(UiIcon.Home, 2.5f, 12, 12, 3, 21.5f, 12);
        Path(UiIcon.Home, 5, 10, 5, 21, 19, 21, 19, 10);
        Path(UiIcon.Home, 10, 21, 10, 15, 14, 15, 14, 21);

        Circle(UiIcon.Ban, 12, 12, 9);
        Path(UiIcon.Ban, 5.7f, 5.7f, 18.3f, 18.3f);

        Texture = UiTextures.Create(pixels, width);

        void Path(UiIcon icon, params float[] points)
        {
            var start = new Vector2(points[0], points[1]);
            for (var i = 2; i < points.Length; i += 2)
            {
                var end = new Vector2(points[i], points[i + 1]);
                Stroke(icon, start, end, 0f);
                start = end;
            }
        }

        void Circle(UiIcon icon, float x, float y, float radius)
        {
            var center = new Vector2(x, y);
            Stroke(icon, center, center, radius);
        }

        // 只遍历笔画附近的像素。按像素中心到线段或圆周的距离平滑边缘，交点取最大覆盖率。
        void Stroke(UiIcon icon, Vector2 start, Vector2 end, float radius)
        {
            start *= scale;
            end *= scale;
            radius *= scale;
            var line = end - start;
            var inverse = line.sqrMagnitude > 0f ? 1f / line.sqrMagnitude : 0f;
            var pad = radius + edge;
            var left = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(start.x, end.x) - pad));
            var right = Mathf.Min(size, Mathf.CeilToInt(Mathf.Max(start.x, end.x) + pad));
            var top = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(start.y, end.y) - pad));
            var bottom = Mathf.Min(size, Mathf.CeilToInt(Mathf.Max(start.y, end.y) + pad));
            for (var y = top; y < bottom; y++)
            {
                var row = (size - 1 - y) * width + (int)icon * size;
                for (var x = left; x < right; x++)
                {
                    var point = new Vector2(x + 0.5f, y + 0.5f) - start;
                    var t = Mathf.Clamp01(Vector2.Dot(point, line) * inverse);
                    var distance = Mathf.Abs((point - line * t).magnitude - radius);
                    var alpha = Mathf.Clamp01(edge - distance);
                    if (alpha > pixels[row + x].a) pixels[row + x] = UiPalette.WithAlpha(Color.white, alpha);
                }
            }
        }
    }
}
