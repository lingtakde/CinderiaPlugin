using UnityEngine;

namespace CinderiaPlugin.UI.Theme;

// 侧栏底部的夜林剪影。使用独立的固定种子，不影响游戏的随机序列。
internal static class PineForest
{
    private const int Width = 1024;
    private const int Height = 512;

    public static Texture2D Bake()
    {
        var mask = new byte[Width * Height];
        var ground = new int[Width];
        var random = new System.Random(125);
        for (var x = 0; x < Width; x++)
        {
            var u = (x + 0.5f) / Width;
            var slope = (u - 0.44f) * 2f;
            ground[x] = (int)(58f + slope * slope * 92f + 16f * Mathf.Sin(u * 13f) + 7f * Mathf.Sin(u * 37f));
            for (var y = 0; y < ground[x]; y++) mask[y * Width + x] = 255;
        }

        // 远处的小树成片，前面几棵高树拉开高低，边缘在两端留出空隙。
        for (var i = 0; i < 84; i++)
        {
            var x = (i * Width + random.Next(Width)) / 84;
            Tree(x, random.Next(40, 84) + (int)(random.NextDouble() * ground[x] * 0.5));
        }

        foreach (var (x, size) in new[] { (66, 236), (190, 148), (330, 122), (505, 166), (648, 128), (772, 196), (896, 262), (984, 214) })
        {
            Tree(x, size);
        }

        return UiTextures.Mask(mask, Width);

        void Tree(int center, int size)
        {
            var top = Mathf.Min(Height - 1, ground[center] + size - 10);
            var tiers = random.Next(8, 14);
            float left = 0f, right = 0f;
            for (var row = 0; row < size; row++)
            {
                var t = (float)row / size;
                var tier = t * tiers;
                var bough = tier - Mathf.Floor(tier);
                var spread = size * (0.004f + 0.155f * t) * (0.34f + 0.78f * bough * bough);
                // 两侧枝条各自参差，隔几行才变化，轮廓不会变成毛刺。
                if (row % 3 == 0)
                {
                    left = (float)random.NextDouble() * 0.45f + 0.74f;
                    right = (float)random.NextDouble() * 0.45f + 0.74f;
                }

                var from = center - spread * left;
                var to = center + spread * right;
                for (var x = Mathf.Max(0, Mathf.FloorToInt(from)); x <= Mathf.Min(Width - 1, Mathf.CeilToInt(to)); x++)
                {
                    var cover = (byte)(255f * Mathf.Clamp01(Mathf.Min(x - from + 0.5f, to - x + 0.5f)));
                    var index = (top - row) * Width + x;
                    if (cover > mask[index]) mask[index] = cover;
                }
            }
        }
    }
}
