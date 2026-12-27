using System;
using UnityEngine;
using CinderiaPlugin.Core.Logging;
using CinderiaPlugin.UI.Theme;

namespace CinderiaPlugin.UI.Rendering;

// 顺序与 build.py 里的 PASSES 一致。
internal enum MenuPass
{
    Bake, Blur, Glass, Bezel, Shade, Rimlight, Cover, Iron, Fluid, Tile, Portrait, Burst, Target, Plate,
    Count
}

// 加载内嵌的着色器，并传递每次绘制的参数。加载失败只提示一次，界面改用纯色绘制。
internal static class MenuShader
{
    private const string Resource = "menu.bundle";
    private const int NoiseSize = 512;

    private static readonly int FrameId = Shader.PropertyToID("_Frame");
    private static readonly int RectId = Shader.PropertyToID("_Rect");
    private static readonly int BoxId = Shader.PropertyToID("_Box");
    private static readonly int PointerId = Shader.PropertyToID("_Pointer");
    private static readonly int LookId = Shader.PropertyToID("_Look");
    private static readonly int MoreId = Shader.PropertyToID("_More");
    private static readonly int TintId = Shader.PropertyToID("_Tint");
    private static readonly int DeepId = Shader.PropertyToID("_Deep");
    private static readonly int UvId = Shader.PropertyToID("_Uv");
    private static readonly int TexelId = Shader.PropertyToID("_Texel");
    private static readonly int NoiseId = Shader.PropertyToID("_Noise");
    private static readonly int SceneId = Shader.PropertyToID("_Scene");
    private static readonly int PinesId = Shader.PropertyToID("_Pines");

    private static Material material;
    private static RenderTexture noise;
    private static bool attempted;
    private static Vector2 lamp;
    private static float lampPower;

    public static bool Available
    {
        get
        {
            if (!attempted)
            {
                attempted = true;
                material = Load();
            }

            return material;
        }
    }

    public static void BeginFrame(float time, float glow, float page, Vector2 lampPosition, float power)
    {
        // 显卡重置或切换全屏后，渲染纹理的内容会丢失。
        if (!noise || !noise.IsCreated()) BakeNoise();
        lamp = lampPosition;
        lampPower = power;
        material.SetVector(FrameId, new Vector4(time, glow, UiTheme.Scale, page));
        material.SetTexture(PinesId, UiTheme.Pines);
    }

    // area 是实际绘制的范围，body 是其中的主体，两者之差留给投影和辉光。坐标都相对当前的 GUI 区域。
    public static void Draw(MenuPass pass, Rect area, Rect body, Vector4 look, Vector4 more = default, Texture texture = null)
        => DrawPart(pass, area, area, body, look, more, texture);

    // 只画 area 中的 part 部分，图案仍按完整区域计算。窗口四周的斜面分四条画，不必铺满整个窗口。
    public static void DrawPart(MenuPass pass, Rect part, Rect area, Rect body, Vector4 look, Vector4 more = default, Texture texture = null)
    {
        var pointer = GUIUtility.ScreenToGUIPoint(lamp) - area.position;
        material.SetVector(RectId, new Vector4(area.x, area.y, area.width, area.height));
        material.SetVector(BoxId, new Vector4(body.x - area.x, body.y - area.y, body.width, body.height));
        material.SetVector(PointerId, new Vector4(pointer.x, pointer.y, lampPower));
        material.SetVector(LookId, look);
        material.SetVector(MoreId, more);
        var source = new Rect((part.x - area.x) / area.width, (area.yMax - part.yMax) / area.height,
            part.width / area.width, part.height / area.height);
        Graphics.DrawTexture(part, texture ? texture : Texture2D.whiteTexture, source, 0, 0, 0, 0,
            new Color(1f, 1f, 1f, GUI.color.a), material, (int)pass);
    }

    public static void SetColors(Color tint, Color deep = default)
    {
        material.SetVector(TintId, tint);
        material.SetVector(DeepId, deep);
    }

    public static void SetImage(Rect uv) => material.SetVector(UvId, new Vector4(uv.x, uv.y, uv.width, uv.height));

    public static void SetScene(Texture scene, Vector4 mapping)
    {
        material.SetTexture(SceneId, scene);
        material.SetVector(UvId, mapping);
        material.SetVector(TexelId, new Vector4(1f / scene.width, 1f / scene.height));
    }

    public static void Blur(Texture source, RenderTexture target, float spread)
    {
        material.SetVector(TexelId, new Vector4(spread / source.width, spread / source.height));
        Graphics.Blit(source, target, material, (int)MenuPass.Blur);
    }

    public static void Release()
    {
        if (material)
        {
            UnityEngine.Object.Destroy(material.shader);
            UnityEngine.Object.Destroy(material);
        }

        if (noise) UnityEngine.Object.Destroy(noise);
        material = null;
        noise = null;
        attempted = false;
    }

    private static Material Load()
    {
        try
        {
            using var stream = typeof(MenuShader).Assembly.GetManifestResourceStream(Resource);
            var data = new byte[stream.Length];
            for (var read = 0; read < data.Length;) read += stream.Read(data, read, data.Length - read);
            var bundle = AssetBundle.LoadFromMemory(data);
            if (!bundle) throw new InvalidOperationException("资源包与当前引擎版本不符");
            var shader = bundle.LoadAsset<Shader>("menu");
            bundle.Unload(false);
            if (!shader || !shader.isSupported || shader.passCount != (int)MenuPass.Count)
            {
                throw new InvalidOperationException("着色器不受支持");
            }

            // 不加标记会在切换场景时被当作无用资源回收。
            shader.hideFlags = HideFlags.HideAndDontSave;
            return new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }
        catch (Exception ex)
        {
            LogBus.Warn($"菜单材质加载失败，改用简化外观: {ex.Message}");
            return null;
        }
    }

    private static void BakeNoise()
    {
        if (!noise)
        {
            noise = new RenderTexture(NoiseSize, NoiseSize, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                useMipMap = true,
                autoGenerateMips = false,
                hideFlags = HideFlags.HideAndDontSave
            };
            material.SetTexture(NoiseId, noise);
        }

        var previous = RenderTexture.active;
        Graphics.Blit(Texture2D.whiteTexture, noise, material, (int)MenuPass.Bake);
        noise.GenerateMips();
        RenderTexture.active = previous;
    }
}
