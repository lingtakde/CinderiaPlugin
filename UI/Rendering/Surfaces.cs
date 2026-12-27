using UnityEngine;
using CinderiaPlugin.UI.Theme;
using CinderiaPlugin.UI.Widgets;

namespace CinderiaPlugin.UI.Rendering;

// 菜单里所有材质的绘制入口。关闭材质细节或着色器不可用时，画成对应的纯色。
// 只在 Repaint 时绘制，不申请控件 ID，也不影响鼠标命中。
internal static class Surfaces
{
    private const float ShadowSpread = 34f;
    private const float HeatSpread = 14f;
    private const float LiquidSpread = 26f;
    private const float IconSpread = 12f;
    private const float BezelWidth = 6f;

    private static Vector2 lamp;
    private static double lampTime;
    private static UiTween lampPower;

    public static bool Rich { get; private set; }

    // 斜面占用的宽度，贴边的内容从它内侧开始。
    public static int Inset => Rich ? UiTheme.Px(BezelWidth) : 0;

    // 指针像一盏提灯，光比指针慢半拍；离开菜单后在原地熄灭。
    public static void BeginFrame(bool lit, float page)
    {
        Rich = UiTheme.Detailed && MenuShader.Available;
        if (!Rich) return;

        var power = lampPower.To(lit ? 1f : 0f, 0.3f);
        if (lit)
        {
            var pointer = Event.current.mousePosition;
            var follow = 1f - Mathf.Exp(-18f * (float)(UiMotion.Now - lampTime));
            lamp = power > 0f && UiMotion.Enabled ? Vector2.Lerp(lamp, pointer, follow) : pointer;
        }

        lampTime = UiMotion.Now;
        MenuShader.BeginFrame(UiMotion.Phase(1000f, 0.04f) * 1000f, UiTheme.Glow, page, lamp, power * UiTheme.Glow);
    }

    // 玻璃要透出背后的画面。等敌人的方框画完再截取，它们才会一起出现在玻璃后面。
    public static void CaptureBackdrop()
    {
        if (Rich) Backdrop.Capture();
    }

    // ember 是贴着下沿的余烬，只给主窗口用。
    public static void Shade(Rect rect, float ember = 0f)
    {
        if (Event.current.type != EventType.Repaint) return;
        if (!Rich)
        {
            var edge = UiTheme.Px(6f);
            rect.y += UiTheme.Px(4f);
            for (var i = 1; i <= 4; i++) Fill(Grow(rect, i * edge * 0.5f), UiPalette.WithAlpha(Color.black, 0.10f));
            return;
        }

        var spread = UiTheme.Px(ShadowSpread);
        MenuShader.Draw(MenuPass.Shade, Grow(rect, spread), rect, new Vector4(spread, 0.72f, ember));
    }

    // 日志面板和提示用的小块玻璃。
    public static void Glass(Rect rect)
    {
        if (Event.current.type != EventType.Repaint) return;
        if (!Rich)
        {
            Fill(rect, UiPalette.Window);
            Frame(rect, UiPalette.PanelEdge);
            return;
        }

        MenuShader.SetScene(Backdrop.Soft, Backdrop.Map(rect));
        MenuShader.Draw(MenuPass.Glass, rect, rect, default);
    }

    // 主窗口的整块玻璃。selected 是选中项的中线，view 是指针带来的视差，范围为 -1 到 1。
    public static void Window(Rect rect, float sidebar, float selected, float view)
    {
        if (Event.current.type != EventType.Repaint) return;
        if (!Rich)
        {
            Fill(rect, UiPalette.Window);
            Fill(new Rect(rect.x, rect.y, sidebar, rect.height), UiPalette.Sidebar);
            Fill(new Rect(sidebar - UiTheme.LineWidth, rect.y, UiTheme.LineWidth, rect.height), UiPalette.Accent);
            Frame(rect, UiPalette.PanelEdge);
            return;
        }

        MenuShader.SetScene(Backdrop.Soft, Backdrop.Map(rect));
        MenuShader.Draw(MenuPass.Glass, rect, rect, new Vector4(sidebar / UiTheme.Scale, selected / UiTheme.Scale, view, 1f));
    }

    // 玻璃四周的斜面，等所有内容画完再盖上去。
    public static void Bezel(Rect rect)
    {
        if (!Rich || Event.current.type != EventType.Repaint) return;
        var width = UiTheme.Px(BezelWidth);
        var look = new Vector4(width, 0f);
        MenuShader.SetScene(Backdrop.Sharp, Backdrop.Map(rect));
        MenuShader.DrawPart(MenuPass.Bezel, new Rect(rect.x, rect.y, rect.width, width), rect, rect, look);
        MenuShader.DrawPart(MenuPass.Bezel, new Rect(rect.x, rect.yMax - width, rect.width, width), rect, rect, look);
        MenuShader.DrawPart(MenuPass.Bezel, new Rect(rect.x, rect.y + width, width, rect.height - 2f * width), rect, rect, look);
        MenuShader.DrawPart(MenuPass.Bezel, new Rect(rect.xMax - width, rect.y + width, width, rect.height - 2f * width), rect, rect, look);
    }

    // 分区边框上的光：靠近指针的一段被照亮，换页时从左向右点燃。
    public static void Rim(Rect rect)
    {
        if (Rich) MenuShader.Draw(MenuPass.Rimlight, rect, rect, new Vector4(UiTheme.LineWidth, 0f));
    }

    // 受热的铁面。heat 是常驻温度，flash 是点击后的余热，solid 是冷却时的不透明度，fade 表示向右烧散，lift 提亮冷却的铁面。
    public static void Iron(Rect rect, float heat, float hover, float flash = 0f, float solid = 1f, bool fade = false, float lift = 0f)
    {
        if (Event.current.type != EventType.Repaint || rect.width <= 0f) return;
        if (!Rich)
        {
            var cold = Color.Lerp(UiPalette.Control, UiPalette.ControlHover, Mathf.Max(hover, lift));
            var hot = Color.Lerp(UiPalette.Accent, UiPalette.AccentHover, hover);
            // 开关滑块、滑杆和选中标记烧到白热，叠在红色上也看得清。
            hot = Color.Lerp(hot, UiPalette.Flame, Mathf.InverseLerp(0.85f, 1.05f, heat));
            var color = Color.Lerp(cold, hot, Mathf.Clamp01(heat * 2f + flash));
            Fill(rect, UiPalette.WithAlpha(color, Mathf.Max(solid, Mathf.Clamp01(heat * 2f + flash + hover))));
            return;
        }

        MenuShader.Draw(MenuPass.Iron, Grow(rect, UiTheme.Px(HeatSpread)), rect,
            new Vector4(heat, hover, flash, solid), new Vector4(fade ? 1f : 0f, 1f, lift));
    }

    // 槽里的光液。ghost 是正在消退的旧读数，calm 为真时液面静止、没有火星。
    public static void Fluid(Rect rect, float ratio, float ghost, Color tint, Color deep, int marks = 1, bool calm = false)
    {
        if (Event.current.type != EventType.Repaint) return;
        if (!Rich)
        {
            Fill(rect, UiPalette.Well);
            var fill = rect;
            fill.width = Mathf.Round(rect.width * ghost);
            Fill(fill, UiPalette.Ghost);
            fill.width = Mathf.Round(rect.width * ratio);
            Fill(fill, tint);
            return;
        }

        MenuShader.SetColors(tint, deep);
        MenuShader.Draw(MenuPass.Fluid, Grow(rect, UiTheme.Px(LiquidSpread)), rect,
            new Vector4(ratio, ghost, calm ? 0f : 1f, marks));
    }

    // 带底格的图标。没有图片时只画底格，由调用方在上面写字。
    public static void Tile(Rect frame, in GameImage image, Color tint, float hover, float selected, float flash = 0f, float foil = 0f)
    {
        if (Event.current.type != EventType.Repaint) return;
        var area = image.Fit(Grow(frame, -UiTheme.Px(3f)));
        if (!Rich)
        {
            Fill(frame, UiPalette.Well);
            Fill(new Rect(frame.x, frame.yMax - UiTheme.Px(2f), frame.width, UiTheme.Px(2f)), tint);
            if (image.Available) Picture(frame, area, image);
            return;
        }

        DrawIcon(Grow(frame, UiTheme.Px(IconSpread)), area, frame, 1f, image, tint, hover, selected, flash, foil);
    }

    public static void Icon(Rect rect, in GameImage image, Color tint, float hover, float flash = 0f)
    {
        if (Event.current.type != EventType.Repaint || !image.Available) return;
        var area = image.Fit(rect);
        if (Rich) DrawIcon(Grow(rect, UiTheme.Px(IconSpread)), area, rect, 0f, image, tint, hover, 0f, flash, 0f);
        else Picture(rect, area, image);
    }

    // box 是整张立绘的位置，超出 area 的部分不显示。center 和 radius 是法阵主环的圆心和半径，power 是法阵亮度，
    // turn 是附加的转角（圈），drawn 是法阵画出的进度，fade 是底部开始淡出的高度比例。
    public static void Portrait(Rect area, Rect box, in GameImage image, Vector2 center, float radius, float power,
        float turn, float drawn, float fade)
    {
        if (Event.current.type != EventType.Repaint) return;
        if (!Rich)
        {
            Fill(area, UiPalette.Portrait);
            Ring(area, center, radius * 1.31f, UiTheme.LineWidth, 0.4f * power);
            Ring(area, center, radius * 1.13f, UiTheme.LineWidth, 0.3f * power);
            Ring(area, center, radius, UiTheme.Px(2f), power);
            Picture(area, box, image);
            return;
        }

        center -= area.position;
        MenuShader.SetImage(image.Uv);
        MenuShader.Draw(MenuPass.Portrait, area, box,
            new Vector4(fade, center.x / area.width, center.y / area.height, UiMotion.Enabled ? 1f : 0f),
            new Vector4(radius / area.height, power, turn, drawn), image.Texture);
    }

    public static void Burst(Vector2 center, float progress, float seed)
    {
        if (!Rich) return;
        var radius = UiTheme.Px(84f);
        var area = new Rect(center.x - radius, center.y - radius, radius * 2f, radius * 2f);
        MenuShader.Draw(MenuPass.Burst, area, area, new Vector4(progress, seed));
    }

    // 用原画面盖住菜单不可见的部分。visible 为 1 时菜单完整；burnAway 为真时从 origin 处烧穿，否则从 origin 处烧出菜单。
    public static void Cover(Rect rect, float visible, Vector2 origin, bool burnAway)
    {
        if (!Rich || visible >= 1f || Event.current.type != EventType.Repaint) return;
        MenuShader.SetScene(Backdrop.Sharp, Backdrop.Map(rect));
        MenuShader.Draw(MenuPass.Cover, rect, rect,
            new Vector4(burnAway ? 1f - visible : visible, origin.x - rect.x, origin.y - rect.y, burnAway ? 1f : 0f));
    }

    // 敌人的方框：四角是烧红的铁，中间只连一根细线。heat 是温度，seed 让各个方框的流光错开。
    public static void Target(Rect rect, float heat, float seed)
    {
        if (Event.current.type != EventType.Repaint) return;
        var arm = Mathf.Round(Mathf.Clamp(Mathf.Min(rect.width, rect.height) * 0.22f, UiTheme.Px(7f), UiTheme.Px(20f)));
        var pen = UiTheme.Px(2f);
        if (!Rich)
        {
            Frame(rect, UiPalette.WithAlpha(UiPalette.AccentHover, 0.35f));
            Corners(Grow(rect, 1f), arm + 2f, pen + 2f, UiPalette.WithAlpha(Color.black, 0.5f));
            Corners(rect, arm, pen, Color.Lerp(UiPalette.Accent, UiPalette.Heat, heat));
            return;
        }

        MenuShader.Draw(MenuPass.Target, Grow(rect, UiTheme.Px(HeatSpread)), rect, new Vector4(arm, pen, heat, seed));
    }

    // 敌人的名牌，左边一道宽 bar 的铁条。菜单关着时没有截取背景，用压暗的底色代替玻璃。
    public static void Plate(Rect rect, float bar, float seed)
    {
        if (Event.current.type != EventType.Repaint) return;
        if (!Rich)
        {
            Fill(rect, UiPalette.WithAlpha(UiPalette.Window, 0.88f));
            Frame(rect, UiPalette.PanelEdge);
            Fill(new Rect(rect.x, rect.y, bar, rect.height), UiPalette.AccentHover);
            return;
        }

        MenuShader.Draw(MenuPass.Plate, Grow(rect, UiTheme.Px(HeatSpread)), rect, new Vector4(bar, seed));
    }

    public static void Fill(Rect rect, Color color)
    {
        if (Event.current.type != EventType.Repaint || color.a <= 0f || rect.width <= 0f || rect.height <= 0f) return;
        GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 1f, GUI.color * color, 0f, 0f);
    }

    public static void Frame(Rect rect, Color color) => Border(rect, Vector4.one * UiTheme.LineWidth, color);

    public static Rect Grow(Rect rect, float amount) =>
        new Rect(rect.x - amount, rect.y - amount, rect.width + 2f * amount, rect.height + 2f * amount);

    // 四角的直角标，arm 是边长，pen 是粗细。
    private static void Corners(Rect rect, float arm, float pen, Color color)
    {
        for (var corner = 0; corner < 4; corner++)
        {
            var right = (corner & 1) != 0;
            var bottom = (corner & 2) != 0;
            Border(new Rect(right ? rect.xMax - arm : rect.x, bottom ? rect.yMax - arm : rect.y, arm, arm),
                new Vector4(right ? 0f : pen, bottom ? 0f : pen, right ? pen : 0f, bottom ? pen : 0f), color);
        }
    }

    // 中间留空的矩形，四边一次画完。widths 依次是左、上、右、下的粗细。
    private static void Border(Rect rect, Vector4 widths, Color color) =>
        GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 1f, GUI.color * color, widths, 0f);

    // 圆环超出 area 的部分不显示。
    private static void Ring(Rect area, Vector2 center, float radius, float width, float alpha)
    {
        GUI.BeginGroup(area);
        center -= area.position;
        GUI.DrawTexture(new Rect(center.x - radius, center.y - radius, radius * 2f, radius * 2f), Texture2D.whiteTexture,
            ScaleMode.StretchToFill, true, 1f, GUI.color * UiPalette.WithAlpha(UiPalette.AccentHover, Mathf.Clamp01(alpha)), width, radius);
        GUI.EndGroup();
    }

    private static void DrawIcon(Rect area, Rect box, Rect frame, float plate, in GameImage image, Color tint,
        float hover, float selected, float flash, float foil)
    {
        MenuShader.SetColors(tint, image.Ink);
        MenuShader.SetImage(image.Uv);
        MenuShader.Draw(MenuPass.Tile, area, box, new Vector4(hover, selected, flash, foil),
            new Vector4(frame.x - area.x, frame.y - area.y, frame.width, plate),
            image.Available ? image.Texture : UiTheme.Clear);
    }

    private static void Picture(Rect area, Rect box, in GameImage image)
    {
        var visible = Rect.MinMaxRect(Mathf.Max(area.x, box.x), Mathf.Max(area.y, box.y),
            Mathf.Min(area.xMax, box.xMax), Mathf.Min(area.yMax, box.yMax));
        if (visible.width <= 0f || visible.height <= 0f) return;
        var uv = image.Uv;
        var previous = GUI.color;
        GUI.color = previous * image.Ink;
        GUI.DrawTextureWithTexCoords(visible, image.Texture, new Rect(
            uv.x + (visible.x - box.x) / box.width * uv.width,
            uv.y + (box.yMax - visible.yMax) / box.height * uv.height,
            visible.width / box.width * uv.width,
            visible.height / box.height * uv.height));
        GUI.color = previous;
    }
}
