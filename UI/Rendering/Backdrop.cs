using UnityEngine;
using CinderiaPlugin.UI.Theme;

namespace CinderiaPlugin.UI.Rendering;

// 菜单背后的画面。每帧截取一次，再逐级缩小、放大成柔和的底色，全程留在显存里。
internal static class Backdrop
{
    private static bool flipped;

    public static RenderTexture Sharp { get; private set; }
    public static RenderTexture Soft { get; private set; }

    public static void Capture()
    {
        Release();
        var width = Screen.width;
        var height = Screen.height;
        var previous = RenderTexture.active;
        Sharp = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
        Sharp.filterMode = FilterMode.Bilinear;
        ScreenCapture.CaptureScreenshotIntoRenderTexture(Sharp);
        // 直接从屏幕取得的图像上下颠倒，从渲染纹理取得的不会。
        flipped = SystemInfo.graphicsUVStartsAtTop && !previous;

        // 模糊半径跟随菜单大小，高分辨率下多缩小一级。
        var levels = UiTheme.Scale > 1.7f ? 4 : 3;
        var image = Resize(Sharp, width / 4, height / 4, 1f);
        for (var i = 1; i < levels; i++) image = Resize(image, image.width / 2, image.height / 2, 1f);
        for (var i = 1; i < levels; i++) image = Resize(image, image.width * 2, image.height * 2, 0.75f);
        Soft = image;
        RenderTexture.active = previous;
    }

    // 临时纹理由 Unity 的缓存池管理，菜单关闭几帧后会自动释放显存。
    public static void Release()
    {
        if (Sharp) RenderTexture.ReleaseTemporary(Sharp);
        if (Soft) RenderTexture.ReleaseTemporary(Soft);
        Sharp = Soft = null;
    }

    // 返回左上角的纹理坐标，以及向右、向下每移动一个像素的增量。
    public static Vector4 Map(Rect rect)
    {
        var origin = GUIUtility.GUIToScreenPoint(rect.position);
        var x = 1f / Screen.width;
        var y = 1f / Screen.height;
        return flipped
            ? new Vector4(origin.x * x, origin.y * y, x, y)
            : new Vector4(origin.x * x, 1f - origin.y * y, x, -y);
    }

    private static RenderTexture Resize(RenderTexture source, int width, int height, float spread)
    {
        var target = RenderTexture.GetTemporary(Mathf.Max(1, width), Mathf.Max(1, height), 0, RenderTextureFormat.ARGB32);
        target.filterMode = FilterMode.Bilinear;
        target.wrapMode = TextureWrapMode.Clamp;
        MenuShader.Blur(source, target, spread);
        if (source != Sharp) RenderTexture.ReleaseTemporary(source);
        return target;
    }
}
