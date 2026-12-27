using UnityEngine;
using CinderiaPlugin.Core;

namespace CinderiaPlugin.UI.Theme;

// 按钮表面由 Surfaces.Iron 绘制，这里只描述常驻温度、冷却时的不透明度和文字。
internal sealed class ButtonStyle
{
    public ButtonStyle(GUIStyle text, Color normal, Color hover, float heat = 0f, float solid = 1f)
    {
        Text = text;
        Normal = normal;
        Hover = hover;
        Heat = heat;
        Solid = solid;
    }

    public GUIStyle Text { get; }
    public Color Normal { get; }
    public Color Hover { get; }
    public float Heat { get; }
    public float Solid { get; }
}

internal static class UiTheme
{
    private const float ReferenceHeight = 1080f;

    private static readonly string[] FontNames = { "Microsoft YaHei UI", "Microsoft YaHei", "微软雅黑", "SimHei", "黑体" };

    private static GUISkin skin;
    private static Font font;
    private static Texture2D pines;
    private static Texture2D clear;

    public static float Scale { get; private set; }
    public static bool ScaleLimited { get; private set; }
    public static bool Detailed { get; private set; }
    public static float Glow { get; private set; }
    public static Texture2D Pines => pines ??= PineForest.Bake();
    public static Texture2D Clear => clear ??= UiTextures.Mask(new byte[1], 1);
    public static int LineWidth => Mathf.Max(Px(1), 1);
    public static int LabelColumn => Px(150);
    public static int ColumnGap => Px(32);

    public static GUIStyle Card { get; private set; }
    public static GUIStyle ToastPadding { get; private set; }

    public static GUIStyle Brand { get; private set; }
    public static GUIStyle Version { get; private set; }
    public static GUIStyle PageTitle { get; private set; }
    public static GUIStyle PortraitTitle { get; private set; }
    public static GUIStyle Description { get; private set; }
    public static GUIStyle CardTitle { get; private set; }
    public static GUIStyle Label { get; private set; }
    public static GUIStyle Hint { get; private set; }
    public static GUIStyle HintRight { get; private set; }
    public static GUIStyle HintCenter { get; private set; }
    public static GUIStyle Note { get; private set; }
    public static GUIStyle SmallNote { get; private set; }
    public static GUIStyle BarText { get; private set; }
    public static GUIStyle LogText { get; private set; }
    public static GUIStyle LogTime { get; private set; }
    public static GUIStyle EnemyName { get; private set; }

    public static IconAtlas Icons { get; private set; }
    public static IconAtlas LargeIcons { get; private set; }
    public static GUIStyle NavItem { get; private set; }
    public static GUIStyle NavItemSelected { get; private set; }
    public static GUIStyle ListText { get; private set; }
    public static GUIStyle ListDetail { get; private set; }
    public static GUIStyle ListValue { get; private set; }
    public static GUIStyle ListBadge { get; private set; }
    public static GUIStyle Glyph { get; private set; }
    public static GUIStyle KeyCap { get; private set; }

    public static ButtonStyle Button { get; private set; }
    public static ButtonStyle PrimaryButton { get; private set; }
    public static ButtonStyle DangerButton { get; private set; }
    public static ButtonStyle GhostButton { get; private set; }
    public static ButtonStyle AttributeButton { get; private set; }
    public static ButtonStyle KeyButton { get; private set; }
    public static ButtonStyle CloseButton { get; private set; }
    public static GUIStyle SegmentText { get; private set; }
    public static GUIStyle Input { get; private set; }
    public static GUIStyle NumberInput { get; private set; }
    public static GUIStyle Readout { get; private set; }
    public static GUIStyle SliderThumb { get; private set; }
    public static int ScrollbarWidth { get; private set; }

    public static void Apply(float menuWidth, float menuHeight, Vector2 panelSpace)
    {
        // 尺寸只能在 Layout 阶段变化，否则同一帧的布局与绘制会对不上。
        if (!skin || Event.current.type == EventType.Layout)
        {
            var width = Screen.width;
            var height = Screen.height;
            var requested = Mathf.Max(height / ReferenceHeight, 1f) * CheatApp.Config.MenuScale.Value;
            var fit = Mathf.Min(width / (menuWidth + 24f), height / (menuHeight + 24f));
            // 以窗口居中时两侧的剩余空间为准，保证拖动到任意位置时日志都能放在旁边或上下方。
            var beside = width / (menuWidth + panelSpace.x * 2f);
            var above = height / (menuHeight + panelSpace.y * 2f);
            var limit = Mathf.Min(fit, Mathf.Max(beside, above));
            var target = Mathf.Max(0.5f, Mathf.Min(requested, limit));
            ScaleLimited = requested > target;
            if (!skin || !Mathf.Approximately(target, Scale))
            {
                Scale = target;
                Build();
            }
        }

        if (Event.current.type == EventType.Repaint)
        {
            Detailed = CheatApp.Config.MenuDetails.Value;
            Glow = CheatApp.Config.MenuGlow.Value * 0.01f;
        }
        GUI.skin = skin;
    }

    // 直接缩放字号和尺寸，而不用 GUI.matrix：后者只会放大已渲染的字形，文字会发糊。
    public static int Px(float value) => Mathf.RoundToInt(value * Scale);

    public static void Release()
    {
        UiTextures.ReleaseAll();
        pines = null;
        clear = null;
        Icons = LargeIcons = null;
        if (font) Object.Destroy(font);
        if (skin) Object.Destroy(skin);
        font = null;
        skin = null;
    }

    private static void Build()
    {
        UiTextures.ReleaseScaled();

        if (!skin)
        {
            skin = Object.Instantiate(GUI.skin);
            skin.hideFlags = HideFlags.HideAndDontSave;
            font = LoadFont();
            if (font) skin.font = font;
        }

        Icons = new IconAtlas(Px(20f));
        LargeIcons = new IconAtlas(Px(26f));
        BuildPanels();
        BuildTexts();
        BuildButtons();
        BuildInputs();
        BuildScrollbar();
    }

    private static Font LoadFont()
    {
        // Unity 6 在首选字体缺失时仍可能创建 Font，但 IMGUI 会沿用上一次绘制的文字。
        // 只传入一个已安装的字体，页名、页脚和数值共用它。没有合适的字体时保留原皮肤字体。
        var installed = Font.GetOSInstalledFontNames();
        if (installed == null) return null;

        foreach (var name in FontNames)
        {
            var family = System.Array.Find(installed, value => string.Equals(value, name, System.StringComparison.OrdinalIgnoreCase));
            if (family == null) continue;

            var candidate = Font.CreateDynamicFontFromOSFont(family, 14);
            if (!candidate) continue;
            candidate.hideFlags = HideFlags.HideAndDontSave;
            if (candidate.HasCharacter('中') && candidate.HasCharacter('0')) return candidate;
            Object.Destroy(candidate);
        }

        return null;
    }

    private static void BuildPanels()
    {
        Card = new GUIStyle
        {
            padding = Offset(18, 18, 2, 16),
            margin = Offset(0, 0, 0, 12),
            border = new RectOffset(LineWidth, LineWidth, LineWidth, LineWidth),
            normal = { background = UiTextures.Frame(UiPalette.Panel, UiPalette.PanelEdge, LineWidth) }
        };
        ToastPadding = new GUIStyle { padding = Offset(18, 14, 11, 12) };
    }

    private static void BuildTexts()
    {
        Brand = Text(16, UiPalette.Text, FontStyle.Bold);
        Version = Text(12, UiPalette.TextFaint, alignment: TextAnchor.MiddleRight);
        PageTitle = Text(26, UiPalette.Text, FontStyle.Bold);
        PortraitTitle = Text(30, UiPalette.OnAccent, FontStyle.Bold);
        Description = Text(13, UiPalette.TextMuted);
        CardTitle = Text(15, UiPalette.Text, FontStyle.Bold);
        Label = Text(14, UiPalette.Text);
        Hint = Text(13, UiPalette.TextMuted);
        HintRight = Text(13, UiPalette.TextFaint, alignment: TextAnchor.MiddleRight);
        HintCenter = Text(13, UiPalette.TextFaint, alignment: TextAnchor.MiddleCenter);
        Note = Text(13, UiPalette.TextMuted, alignment: TextAnchor.UpperLeft);
        Note.wordWrap = true;
        SmallNote = Text(12, UiPalette.TextMuted, alignment: TextAnchor.UpperLeft);
        SmallNote.wordWrap = true;
        BarText = Text(20, UiPalette.Text, FontStyle.Bold, TextAnchor.MiddleRight);

        LogText = Text(13, Color.white, alignment: TextAnchor.UpperLeft);
        LogText.wordWrap = true;
        LogTime = Text(12, UiPalette.TextFaint, alignment: TextAnchor.UpperLeft);
        // 字号由设置单独指定，绘制时再填。
        EnemyName = Text(14, Color.white, FontStyle.Bold);

        NavItem = Text(14, Color.white);
        NavItemSelected = Text(14, Color.white, FontStyle.Bold);
        ListText = Text(14, Color.white);
        ListDetail = Text(12, Color.white);
        ListValue = Text(14, Color.white, alignment: TextAnchor.MiddleRight);
        ListBadge = Text(12, Color.white, alignment: TextAnchor.MiddleRight);
        Glyph = Text(18, Color.white, FontStyle.Bold, TextAnchor.MiddleCenter);
        SegmentText = Text(14, Color.white, alignment: TextAnchor.MiddleCenter);
        KeyCap = Text(15, UiPalette.TextMuted, FontStyle.Bold, TextAnchor.MiddleCenter);
        KeyCap.padding = Offset(0, 0, 4, 0);
    }

    private static void BuildButtons()
    {
        var text = Text(14, Color.white, alignment: TextAnchor.MiddleCenter);
        var bold = Text(14, Color.white, FontStyle.Bold, TextAnchor.MiddleCenter);
        Button = new ButtonStyle(text, UiPalette.Text, UiPalette.OnAccent);
        PrimaryButton = new ButtonStyle(bold, UiPalette.OnAccent, UiPalette.OnAccent, 0.50f);
        DangerButton = new ButtonStyle(bold, UiPalette.OnAccent, UiPalette.OnAccent, 0.82f);
        AttributeButton = new ButtonStyle(bold, UiPalette.AccentText, UiPalette.Flame);
        KeyButton = new ButtonStyle(Text(13, Color.white, FontStyle.Bold, TextAnchor.MiddleCenter), UiPalette.TextMuted, UiPalette.OnAccent);
        GhostButton = new ButtonStyle(Text(13, Color.white, alignment: TextAnchor.MiddleCenter),
            UiPalette.TextFaint, UiPalette.OnAccent, solid: 0f);
        var close = Text(22, Color.white, alignment: TextAnchor.MiddleCenter);
        close.padding = Offset(0, 0, 0, 2);
        CloseButton = new ButtonStyle(close, UiPalette.TextMuted, UiPalette.OnAccent, solid: 0f);
    }

    private static void BuildInputs()
    {
        Input = Text(14, UiPalette.Text);
        Input.padding = Offset(12, 12, 0, 0);
        Input.border = new RectOffset(0, 0, 0, LineWidth + 1);
        Input.normal.background = UiTextures.Underline(UiPalette.Well, UiPalette.Thumb, LineWidth);
        Input.hover.background = UiTextures.Underline(UiPalette.Well, UiPalette.ThumbHover, LineWidth);
        Input.focused.background = UiTextures.Underline(UiPalette.Well, UiPalette.AccentText, LineWidth);
        NumberInput = new GUIStyle(Input) { alignment = TextAnchor.MiddleCenter, padding = Offset(6, 6, 0, 0) };
        // 读数平时没有底框，正在输入时才垫上深色。
        Readout = Text(16, Color.white, FontStyle.Bold, TextAnchor.MiddleRight);
        Readout.padding = Offset(8, 8, 0, 0);
        Readout.focused.background = UiTextures.Solid(UiPalette.Well);

        skin.settings.cursorColor = UiPalette.AccentText;
        skin.settings.selectionColor = UiPalette.WithAlpha(UiPalette.Accent, 0.7f);

        SliderThumb = new GUIStyle { fixedWidth = Px(10), fixedHeight = Px(20) };
    }

    // 滚动条的滑块样式按名称从皮肤中查找，因此必须就地修改，不能替换成新样式。
    private static void BuildScrollbar()
    {
        var track = skin.verticalScrollbar;
        track.normal.background = track.hover.background = track.active.background = null;
        track.fixedWidth = Px(4);
        track.margin = Offset(10, 0, 0, 0);
        track.padding = new RectOffset();
        ScrollbarWidth = (int)track.fixedWidth + track.margin.left;

        var thumb = skin.verticalScrollbarThumb;
        thumb.fixedWidth = track.fixedWidth;
        thumb.fixedHeight = 0f;
        thumb.border = thumb.margin = new RectOffset();
        thumb.padding = Offset(0, 0, 12, 12);
        thumb.normal.background = UiTextures.Solid(UiPalette.Thumb);
        thumb.hover.background = UiTextures.Solid(UiPalette.ThumbHover);
        thumb.active.background = UiTextures.Solid(UiPalette.AccentHover);

        foreach (var arrow in new[] { skin.verticalScrollbarUpButton, skin.verticalScrollbarDownButton })
        {
            arrow.normal.background = null;
            arrow.fixedHeight = 0f;
            arrow.fixedWidth = 0f;
        }
    }

    private static GUIStyle Text(
        int size,
        Color color,
        FontStyle fontStyle = FontStyle.Normal,
        TextAnchor alignment = TextAnchor.MiddleLeft)
    {
        return new GUIStyle
        {
            fontSize = Px(size),
            fontStyle = fontStyle,
            alignment = alignment,
            clipping = TextClipping.Clip,
            richText = false,
            normal = { textColor = color },
            hover = { textColor = color },
            active = { textColor = color },
            focused = { textColor = color }
        };
    }

    private static RectOffset Offset(int left, int right, int top, int bottom)
    {
        return new RectOffset(Px(left), Px(right), Px(top), Px(bottom));
    }
}
