using System.Linq;
using UnityEngine;
using CinderiaPlugin.Core;
using CinderiaPlugin.Core.Logging;
using CinderiaPlugin.UI.Pages;
using CinderiaPlugin.UI.Rendering;
using CinderiaPlugin.UI.Theme;
using CinderiaPlugin.UI.Widgets;

namespace CinderiaPlugin.UI;

internal sealed class CheatMenu : MonoBehaviour
{
    private const int WindowId = 9001;
    private const float Width = 960f;
    private const float Height = 680f;
    private const float SidebarWidth = 216f;
    private const float PortraitHeight = 188f;
    private const float HeaderHeight = 84f;
    private const float Padding = 24f;
    private const float NavPadding = 24f;
    private const float GroupGap = 12f;
    private const float FooterHeight = 48f;
    private const float OpenDuration = 0.55f;
    private const float CloseDuration = 0.4f;
    private const float SummonDuration = 1.8f;
    private const string Version = "v" + MyPluginInfo.PLUGIN_VERSION;

    private readonly EspOverlay espOverlay = new EspOverlay();
    private readonly LogOverlay logOverlay = new LogOverlay();
    private readonly ClickEffects clicks = new ClickEffects();

    private (MenuPage Page, UiIcon Icon)[][] groups;
    private MenuPage currentPage;
    private MenuPage requestedPage;
    private GUI.WindowFunction drawWindow;
    private Rect windowRect;
    private bool isDragging;
    private float itemHeight;
    private bool requestedVisible;
    private GameImage portrait;
    private bool showPortrait;
    private bool requestedPortrait;
    private bool resetFocus;
    private UiTween visibility;
    private UiTween pageEntry;
    private UiTween pageLight;
    private UiTween indicator;
    private UiTween parallax;
    private UiTween summon;
    private float opacity;
    private float pageProgress = 1f;
    private Vector2 burnPointer;
    private Vector2 burnOrigin;
    private bool burnPending;
    private bool burnAway;

    public static CheatMenu Instance { get; private set; }

    public static bool IsVisible { get; private set; }

    public static bool IsPointerOverMenu
    {
        get
        {
            if (!IsVisible || !Instance)
            {
                return false;
            }

            var pointer = Input.mousePosition;
            pointer.y = Screen.height - pointer.y;
            return Instance.windowRect.Contains(pointer) || Instance.logOverlay.Bounds.Contains(pointer);
        }
    }

    public static void Create()
    {
        var go = new GameObject("CinderiaCheatMenu");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<CheatMenu>();
        go.AddComponent<MenuInput>();
        LogBus.Info("菜单已就绪，按 ` 键打开");
    }

    public void Toggle() => SetVisible(!requestedVisible);

    private void Awake()
    {
        groups = new[]
        {
            new (MenuPage, UiIcon)[]
            {
                (new PlayerPage(), UiIcon.User),
                (new CombatPage(), UiIcon.Sword),
                (new InventoryPage(), UiIcon.Backpack)
            },
            new (MenuPage, UiIcon)[]
            {
                (new TeleportPage(), UiIcon.Pin),
                (new ProgressionPage(), UiIcon.Flag)
            },
            new (MenuPage, UiIcon)[]
            {
                (new ItemSpawnPage(), UiIcon.Box),
                (new RuneSpawnPage(), UiIcon.Gem),
                (new SkillSpawnPage(), UiIcon.Bolt),
                (new BuffSpawnPage(), UiIcon.Shield),
                (new EnemySpawnPage(), UiIcon.Skull)
            },
            new (MenuPage, UiIcon)[]
            {
                (new VisualPage(), UiIcon.Eye),
                (new VfxPage(), UiIcon.Sparkles)
            }
        };
        var count = groups.Sum(g => g.Length);
        itemHeight = (Height - PortraitHeight - FooterHeight - GroupGap * (groups.Length + 1)) / count;
        currentPage = requestedPage = groups[0][0].Page;
        drawWindow = DrawWindow;
        visibility.Snap(0f);
    }

    private void OnDestroy()
    {
        if (Instance != this) return;

        Instance = null;
        IsVisible = false;
        Backdrop.Release();
        MenuShader.Release();
        UiTheme.Release();
    }

    private void Update()
    {
        UiMotion.BeginFrame(Time.unscaledTimeAsDouble, CheatApp.Config.MenuAnimations.Value);
        Backdrop.Release();

        // 关闭动画结束前保留可见区域的输入拦截，避免误触游戏。没有动画时也多留一帧，让正在修改的数值来得及应用。
        opacity = visibility.To(requestedVisible ? 1f : 0f, requestedVisible ? OpenDuration : CloseDuration, steady: true);
        IsVisible = requestedVisible || opacity > 0f || TextFields.IsTyping;

        CheatApp.Features.UpdateAll();
    }

    // 火线从指针处烧开；指针不在菜单上时从左下角开始。烧到一半又反向操作时，沿原来的火线退回。
    private void SetVisible(bool visible)
    {
        requestedVisible = visible;
        resetFocus = true;
        if (opacity > 0f && opacity < 1f) return;

        // 第一次打开时窗口还没有位置，起点等到绘制时再换算。
        burnAway = !visible;
        burnPending = true;
        burnPointer = Input.mousePosition;
        burnPointer.y = Screen.height - burnPointer.y;
        if (!visible) return;
        pageLight.Snap(0f);
        summon.Snap(0f);
    }

    private void OnGUI()
    {
        var current = Event.current;
        if (current.type == EventType.Layout)
        {
            logOverlay.Refresh();
            if (!IsVisible)
            {
                portrait = default;
                requestedPortrait = false;
            }
            if (resetFocus)
            {
                GUIUtility.keyboardControl = GUIUtility.hotControl = 0;
                clicks.Clear();
                parallax.Snap(0f);
                resetFocus = false;
            }
        }

        if (!IsVisible && !logOverlay.HasToasts && !CheatApp.Config.EspEnabled.Value) return;

        // 点到菜单外面时窗口收不到事件，要在这里结束打字。
        if (current.type == EventType.MouseDown) TextFields.Blur();

        // 关闭过程中只保留布局和绘制，不再响应按钮、键盘或列表双击。
        if ((!requestedVisible || opacity <= 0f) && current.type != EventType.Layout && current.type != EventType.Repaint)
        {
            BlockPointer(current);
            return;
        }

        var previousSkin = GUI.skin;
        var previousColor = GUI.color;
        var previousContent = GUI.contentColor;
        var previousBackground = GUI.backgroundColor;
        try
        {
            UiTheme.Apply(Width, Height, LogOverlay.MinimumSpace);
            // 先画 ESP，避免方框盖住日志或受菜单透明度影响。
            if (current.type == EventType.Repaint)
            {
                Controls.BeginPaint();
                Surfaces.BeginFrame(IsPointerOverMenu && requestedVisible, pageLight.To(1f, 0.7f));
                espOverlay.Draw();
                if (IsVisible || logOverlay.HasToasts) Surfaces.CaptureBackdrop();
            }

            if (IsVisible)
            {
                windowRect = FitToScreen(windowRect);
                if (burnPending)
                {
                    burnPending = false;
                    burnOrigin = windowRect.Contains(burnPointer)
                        ? burnPointer - windowRect.position
                        : new Vector2(0f, windowRect.height);
                }

                // 火线走过一半才显出投影，否则还没烧到的地方会先露出窗口的直边。
                GUI.color = UiPalette.WithAlpha(previousColor, Mathf.InverseLerp(0.5f, 1f, opacity));
                Surfaces.Shade(windowRect, 1f);
                GUI.color = UiPalette.WithAlpha(previousColor, opacity);
                logOverlay.DrawPanel(windowRect);
                // 主窗口由火线揭开，不需要整体淡入淡出。
                if (Surfaces.Rich) GUI.color = previousColor;
                windowRect = MoveWindow(GUI.Window(WindowId, windowRect, drawWindow, GUIContent.none, GUIStyle.none));
            }
            else if (current.type == EventType.Repaint && logOverlay.HasToasts)
            {
                logOverlay.DrawToasts();
            }
        }
        finally
        {
            GUI.backgroundColor = previousBackground;
            GUI.contentColor = previousContent;
            GUI.color = previousColor;
            GUI.skin = previousSkin;
        }

        BlockPointer(current);
    }

    private static void BlockPointer(Event current)
    {
        if ((current.isMouse || current.isScrollWheel) && IsPointerOverMenu) current.Use();
    }

    private static Rect FitToScreen(Rect rect)
    {
        if (rect.width == 0f)
        {
            var saved = CheatApp.Config.MenuPosition.Value;
            rect.position = saved.x < 0f ? Vector2.one * UiTheme.Px(48f) : saved;
        }

        rect.width = Mathf.Min(UiTheme.Px(Width), Screen.width);
        rect.height = Mathf.Min(UiTheme.Px(Height), Screen.height);
        rect.x = Mathf.Round(Mathf.Clamp(rect.x, 0f, Screen.width - rect.width));
        rect.y = Mathf.Round(Mathf.Clamp(rect.y, 0f, Screen.height - rect.height));
        return rect;
    }

    // 拖动窗口时每次移动都会返回新位置，松开鼠标后再保存。
    private Rect MoveWindow(Rect rect)
    {
        isDragging |= rect.position != windowRect.position;
        if (isDragging && GUIUtility.hotControl == 0)
        {
            isDragging = false;
            CheatApp.Config.MenuPosition.Value = FitToScreen(rect).position;
        }

        return rect;
    }

    private void DrawWindow(int id)
    {
        // 窗口先于 OnGUI 收到鼠标和键盘事件，关闭途中的点击要在这里拦下。
        if (!requestedVisible && Event.current.type != EventType.Layout && Event.current.type != EventType.Repaint)
        {
            BlockPointer(Event.current);
            return;
        }

        TextFields.BeginEvent();
        // 菜单键不应被输入框当作文字接收。
        if (Event.current.type == EventType.KeyDown
            && (Event.current.keyCode == KeyCode.BackQuote || Event.current.character == '`'))
        {
            Event.current.Use();
        }

        // 切页和查看完整立绘都会改变控件数量，等到下一次 Layout 再生效。
        if (Event.current.type == EventType.Layout)
        {
            portrait = GameImage.FromPackage("小红立绘新");
            if (!portrait.Available) requestedPortrait = false;
            if (currentPage != requestedPage || showPortrait != requestedPortrait)
            {
                if (showPortrait != requestedPortrait)
                {
                    clicks.Clear();
                    summon.Snap(0f);
                }
                currentPage = requestedPage;
                showPortrait = requestedPortrait;
                pageEntry.Snap(0f);
                pageLight.Snap(0f);
                TextFields.Blur();
            }

            pageProgress = pageEntry.To(1f, 0.24f);
        }

        var canvas = new Rect(0f, 0f, windowRect.width, windowRect.height);
        if (showPortrait) DrawFullPortrait(canvas);
        else DrawMenu(canvas);
        Surfaces.Bezel(canvas);
        Surfaces.Cover(canvas, opacity, burnOrigin, burnAway);
    }

    private void DrawMenu(Rect canvas)
    {
        var pointer = Event.current.mousePosition;
        var press = Event.current.type == EventType.MouseDown && Event.current.button == 0;
        var sidebar = UiTheme.Px(SidebarWidth);
        DrawSidebar(canvas, sidebar);
        DrawHeader();

        var previous = GUI.color;
        GUI.color = UiPalette.WithAlpha(previous, pageProgress);
        DrawPage(UiTheme.Px(10f * (1f - pageProgress)));
        GUI.color = previous;

        // 在拖动窗口之前观察控件已经消费的左键事件，不抢焦点，也不在空白处触发。
        if (press && Event.current.type == EventType.Used && canvas.Contains(pointer) && CheatApp.Config.MenuClickEffects.Value)
        {
            clicks.Play(pointer);
        }

        if (Event.current.type == EventType.Repaint) clicks.Draw();
        GUI.DragWindow(new Rect(sidebar, 0f, windowRect.width - sidebar, UiTheme.Px(HeaderHeight)));
    }

    private void DrawSidebar(Rect canvas, float width)
    {
        // 先按逻辑坐标分配整列高度，最后再取整，避免缩放时逐行累积误差。
        var top = PortraitHeight;
        var selectedY = top;
        foreach (var group in groups)
        {
            top += GroupGap;
            foreach (var (page, _) in group)
            {
                if (page == currentPage) selectedY = top;
                top += itemHeight;
            }
        }

        var marker = selectedY;
        var view = 0f;
        if (Event.current.type == EventType.Repaint)
        {
            marker = indicator.To(selectedY, 0.24f);
            var pointer = canvas.Contains(Event.current.mousePosition)
                ? Event.current.mousePosition.x * 2f / canvas.width - 1f
                : 0f;
            view = parallax.To(UiMotion.Enabled ? pointer : 0f, 0.5f);
            Surfaces.Window(canvas, width, UiTheme.Px(marker + itemHeight * 0.5f), view);
        }

        DrawPortrait(new Rect(0f, 0f, width, UiTheme.Px(PortraitHeight)), view);
        // 选中项的铁条在各行之间滑动，经过时照亮文字。
        var bar = Rect.MinMaxRect(Surfaces.Inset, UiTheme.Px(marker), width - UiTheme.Px(6f), UiTheme.Px(marker + itemHeight));
        Surfaces.Iron(bar, 0.52f, 0f, solid: 0f, fade: true);
        Surfaces.Iron(new Rect(bar.x, bar.y, UiTheme.Px(3f), bar.height), 1.15f, 0f);

        var inset = UiTheme.Px(NavPadding);
        var column = width - 2f * inset;
        top = PortraitHeight;
        for (var group = 0; group < groups.Length; group++)
        {
            if (group != 0)
            {
                Surfaces.Fill(new Rect(inset, UiTheme.Px(top + GroupGap / 2f), column, UiTheme.LineWidth), UiPalette.PanelEdge);
            }

            top += GroupGap;
            foreach (var (page, icon) in groups[group])
            {
                var row = Rect.MinMaxRect(Surfaces.Inset, UiTheme.Px(top), width - UiTheme.Px(6f), UiTheme.Px(top + itemHeight));
                DrawNavItem(row, page, icon, Mathf.Clamp01(1f - Mathf.Abs(marker - top) / itemHeight));
                top += itemHeight;
            }
        }

        var footer = new Rect(inset, windowRect.height - UiTheme.Px(FooterHeight), column, UiTheme.Px(FooterHeight));
        Surfaces.Fill(new Rect(inset, footer.y, column, UiTheme.LineWidth), UiPalette.PanelEdge);
        Controls.Label(footer, "CINDERIA", UiTheme.Brand);
        Controls.Label(footer, Version, UiTheme.Version);
    }

    private void DrawPortrait(Rect rect, float view)
    {
        var hover = Controls.Hover(rect);
        if (GUI.Button(rect, GUIContent.none, GUIStyle.none)) requestedPortrait = portrait.Available;
        if (Event.current.type != EventType.Repaint || !portrait.Available) return;

        // 帽尖和左侧帽檐留在画内，悬停放大时尽量保持面部位置稳定。
        var crop = rect;
        crop.xMin += UiTheme.Px(Mathf.Lerp(18f, 14f, hover));
        crop.yMin += UiTheme.Px(Mathf.Lerp(12f, 6f, hover));
        // 法阵在人物身后，随指针反向错开一点，悬停时更亮，并多转过一小段。
        var center = new Vector2(108f - 2.5f * view, 100f) * UiTheme.Scale;
        var drawn = summon.To(1f, SummonDuration, steady: true);
        Surfaces.Portrait(rect, portrait.Cover(crop, Mathf.Lerp(1.25f, 1.29f, hover)), portrait,
            center, (77f + 1.5f * hover) * UiTheme.Scale, 1.08f + 0.36f * hover, SummonTurn(drawn) + 0.03f * hover, drawn, 0.74f);
        if (hover <= 0f) return;

        var hint = new Rect(rect.x, rect.yMax - UiTheme.Px(22f), rect.width, UiTheme.Px(20f));
        Controls.DrawText(hint, "查看立绘", UiTheme.HintCenter, UiPalette.WithAlpha(Color.white, hover));
    }

    private void DrawFullPortrait(Rect canvas)
    {
        if (GUI.Button(canvas, GUIContent.none, GUIStyle.none)) requestedPortrait = false;
        if (Event.current.type != EventType.Repaint || !portrait.Available) return;

        var inset = UiTheme.Px(32f);
        var stage = canvas;
        stage.xMin += UiTheme.Px(120f * pageProgress);
        var drawn = summon.To(1f, SummonDuration, steady: true);
        Surfaces.Portrait(canvas, portrait.Fit(Surfaces.Grow(stage, -UiTheme.Px(22f))), portrait,
            new Vector2(410f + 60f * pageProgress, 300f) * UiTheme.Scale, (190f + 26f * pageProgress) * UiTheme.Scale, 1.08f * pageProgress,
            SummonTurn(drawn), drawn, 1f);
        var ink = UiPalette.WithAlpha(Color.white, pageProgress);
        Controls.DrawText(new Rect(inset, canvas.height - UiTheme.Px(100f), UiTheme.Px(200f), UiTheme.Px(44f)), "小红", UiTheme.PortraitTitle, ink);
        Controls.DrawText(new Rect(inset, canvas.height - UiTheme.Px(56f), UiTheme.Px(200f), UiTheme.Px(22f)), "点击任意处返回", UiTheme.Hint, ink);
    }

    // 画出法阵时各层先快后慢地转到位。
    private static float SummonTurn(float drawn) => 0.24f * (1f - UiMotion.EaseOut(drawn));

    private void DrawNavItem(Rect row, MenuPage page, UiIcon icon, float lit)
    {
        var hover = Controls.Hover(row);
        if (GUI.Button(row, GUIContent.none, GUIStyle.none)) requestedPage = page;
        if (Event.current.type != EventType.Repaint) return;

        var selected = currentPage == page;
        if (!selected && hover > 0f) Surfaces.Iron(row, 0f, hover, solid: 0f, fade: true);
        var inset = UiTheme.Px(NavPadding);
        var size = UiTheme.Icons.Size;
        var glyph = new Rect(inset + UiTheme.Px(2f) * hover, Mathf.Round(row.center.y - size / 2f), size, size);
        var bright = Mathf.Max(lit, hover);
        UiTheme.Icons.Draw(glyph, icon, Color.Lerp(UiPalette.TextFaint, UiPalette.OnAccent, bright));
        row.xMin = glyph.xMax + UiTheme.Px(14f);
        Controls.DrawText(row, page.Title, selected ? UiTheme.NavItemSelected : UiTheme.NavItem,
            Color.Lerp(UiPalette.TextMuted, UiPalette.OnAccent, bright));
    }

    private void DrawHeader()
    {
        var left = UiTheme.Px(SidebarWidth + Padding);
        var closeSize = UiTheme.Px(34f);
        var close = new Rect(windowRect.width - closeSize - UiTheme.Px(Padding), UiTheme.Px(22f), closeSize, closeSize);
        var key = new Rect(close.x - UiTheme.Px(146f), UiTheme.Px(28f), UiTheme.Px(22f), UiTheme.Px(22f));
        if (TextFields.IsEditingNumber)
        {
            Controls.Label(Rect.MinMaxRect(key.x, key.y, close.x - UiTheme.Px(10f), key.yMax), "回车应用，Esc 取消", UiTheme.HintRight);
        }
        else
        {
            Surfaces.Iron(key, 0f, 0f);
            Controls.Label(key, "`", UiTheme.KeyCap);
            var hint = Rect.MinMaxRect(key.xMax + UiTheme.Px(8f), key.y, close.x - UiTheme.Px(10f), key.yMax);
            Controls.Label(hint, "显示 / 隐藏菜单", UiTheme.Hint);
        }

        // 标题随火线从左向右显现。
        var width = key.x - left - UiTheme.Px(10f);
        GUI.BeginGroup(new Rect(left, 0f, width * pageProgress, UiTheme.Px(HeaderHeight)));
        Controls.Label(new Rect(0f, UiTheme.Px(17f), width, UiTheme.Px(34f)), currentPage.Title, UiTheme.PageTitle);
        Controls.Label(new Rect(0f, UiTheme.Px(52f), width, UiTheme.Px(20f)), currentPage.Description, UiTheme.Description);
        GUI.EndGroup();
        if (Controls.Button(close, "×", UiTheme.CloseButton)) SetVisible(false);
    }

    private void DrawPage(float shift)
    {
        var left = UiTheme.Px(SidebarWidth + Padding);
        var top = UiTheme.Px(HeaderHeight);
        GUILayout.BeginArea(new Rect(
            left + shift,
            top,
            windowRect.width - left - UiTheme.Px(Padding),
            windowRect.height - top - UiTheme.Px(12f)));
        currentPage.Draw();
        GUILayout.EndArea();
    }
}
