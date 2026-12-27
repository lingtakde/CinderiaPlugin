using UnityEngine;
using CinderiaPlugin.Core.Logging;
using CinderiaPlugin.UI.Rendering;
using CinderiaPlugin.UI.Theme;

namespace CinderiaPlugin.UI.Widgets;

// 菜单里接收键盘的控件。引擎的输入框每按一个键就返回新文字，数值要等输入完才能生效，所以先存成草稿。
internal static class TextFields
{
    private sealed class FieldState
    {
        public int Control;
        public int Frame;
        public string Initial;
        public string Draft;
        public bool SelectOnRelease;
        public UiTween Focus;
    }

    private static int typingFrame = -2;
    private static object captureTarget;

    // 有输入框正在接收键盘，或正在等待新的快捷键。控件突然消失时，下一帧就不再算数。
    public static bool IsTyping => Time.frameCount - typingFrame <= 1;

    // 正在修改数值，还没有应用。
    public static bool IsEditingNumber { get; private set; }

    // 每次事件开始时调用。点下鼠标先让输入框失去焦点，点中的若还是输入框，它会自己取回来。
    public static void BeginEvent()
    {
        if (Event.current.type == EventType.MouseDown) Blur();
        if (Event.current.type == EventType.Layout) IsEditingNumber = false;
    }

    public static void Blur()
    {
        GUIUtility.keyboardControl = 0;
        captureTarget = null;
    }

    // 边输入边生效，适合搜索。回车确认；Esc 先清空文字，再按一次离开。
    public static string Live(Rect rect, string key, string text, string hint, out bool confirmed)
    {
        var state = GetState(key);
        var pressed = TakeKey(state);
        confirmed = pressed == KeyCode.Return;
        if (pressed == KeyCode.Escape && text.Length > 0) text = "";
        else if (pressed != KeyCode.None) Blur();

        text = Draw(rect, text, UiTheme.Input, state, out var editor);
        if (hint != null && text.Length == 0 && editor == null) Controls.Label(UiTheme.Input.padding.Remove(rect), hint, UiTheme.Hint);
        return text;
    }

    // 平时显示 shown，点进去后修改 value。回车、点别处或按 Tab 时返回 true，Esc 放弃修改。
    public static bool Number(Rect rect, string key, string shown, double value, GUIStyle style, out double result)
    {
        result = 0d;
        var text = Edit(rect, key, shown, value, style);
        if (string.IsNullOrWhiteSpace(text)) return false;
        if (NumberText.TryParse(text, out result)) return true;

        LogBus.Warn($"“{text}”不是有效的数字");
        return false;
    }

    // 开始等待按键。target 用来区分是哪个控件在等。
    public static void StartCapture(object target)
    {
        captureTarget = target;
        typingFrame = Time.frameCount;
    }

    // 还在等待时返回 true，等到的键由 key 返回。Esc、点别处、切页或关闭菜单都会取消。
    public static bool CaptureKey(object target, out KeyCode key)
    {
        key = KeyCode.None;
        if (!ReferenceEquals(captureTarget, target)) return false;
        if (!IsTyping)
        {
            captureTarget = null;
            return false;
        }

        typingFrame = Time.frameCount;
        var current = Event.current;
        if (current.type != EventType.KeyDown || current.keyCode == KeyCode.None) return true;

        if (current.keyCode != KeyCode.Escape) key = current.keyCode;
        captureTarget = null;
        current.Use();
        return false;
    }

    // 返回刚确认的新文字，没有时返回空。
    private static string Edit(Rect rect, string key, string shown, double value, GUIStyle style)
    {
        var state = GetState(key);
        if (state == null)
        {
            GUI.TextField(rect, shown, style);
            return null;
        }

        var pressed = TakeKey(state);
        if (pressed == KeyCode.Escape) state.Draft = state.Initial;
        if (pressed != KeyCode.None) Blur();

        // 只在 Layout 时提交，这样调用方改变控件数量也不会出错。输入框消失过的话，草稿已经过时。
        string result = null;
        if (state.Draft != null && Event.current.type == EventType.Layout && !IsFocused(state))
        {
            if (state.Draft != state.Initial && Time.frameCount - state.Frame <= 1) result = state.Draft;
            state.Draft = null;
        }

        state.Frame = Time.frameCount;
        var text = Draw(rect, state.Draft ?? shown, style, state, out var editor);
        if (editor == null) return result;

        IsEditingNumber = true;
        if (state.Draft != null)
        {
            state.Draft = text;
            return null;
        }

        // 刚得到焦点，换成便于修改的写法。用鼠标点进来的等松开再全选，不妨碍拖动选择。
        state.Initial = state.Draft = NumberText.Format(value);
        editor.text = state.Draft;
        if (!state.SelectOnRelease) editor.SelectAll();
        return null;
    }

    // 事件已被别的控件消费时拿不到有效编号，返回空。
    private static FieldState GetState(string key)
    {
        var id = GUIUtility.GetControlID(key.GetHashCode(), FocusType.Passive);
        return Event.current.type == EventType.Used ? null : (FieldState)GUIUtility.GetStateObject(typeof(FieldState), id);
    }

    private static bool IsFocused(FieldState state) =>
        state != null && state.Control != 0 && state.Control == GUIUtility.keyboardControl;

    // 引擎的输入框会吃掉回车和 Esc，要抢在它前面处理。输入法组字时这两个键归输入法。
    private static KeyCode TakeKey(FieldState state)
    {
        var current = Event.current;
        if (current.type != EventType.KeyDown || !IsFocused(state) || Input.compositionString.Length > 0) return KeyCode.None;

        var key = current.keyCode == KeyCode.KeypadEnter ? KeyCode.Return : current.keyCode;
        if (key is not (KeyCode.Return or KeyCode.Escape)) return KeyCode.None;
        current.Use();
        return key;
    }

    // 焦点在这个输入框时，editor 是它的编辑器，否则为空。
    private static string Draw(Rect rect, string text, GUIStyle style, FieldState state, out TextEditor editor)
    {
        // 引擎不公开输入框的控件编号。先抹掉焦点所在编辑器的编号，画完后又写回来的，就是这一个。
        var type = Event.current.type;
        var previous = GUIUtility.keyboardControl;
        editor = GetEditor(previous);
        if (editor != null) editor.controlID = 0;
        text = GUI.TextField(rect, text, style);
        var control = GUIUtility.keyboardControl;
        if (control != previous) editor = GetEditor(control);
        if (editor?.controlID != control) editor = null;
        if (state == null) return text;

        if (editor != null)
        {
            typingFrame = Time.frameCount;
            var entered = state.Control != control;
            if (entered || type == EventType.MouseDown) state.SelectOnRelease = entered && type == EventType.MouseDown;
            if (type == EventType.MouseUp && state.SelectOnRelease)
            {
                state.SelectOnRelease = false;
                if (!editor.hasSelection) editor.SelectAll();
            }
        }

        state.Control = editor == null ? 0 : control;
        if (type != EventType.Repaint) return text;

        // 获得焦点时，底线从中间向两侧烧开。
        var focus = state.Focus.To(editor == null ? 0f : 1f, 0.25f);
        if (focus <= 0f) return text;
        var width = Mathf.Round(rect.width * focus);
        var height = UiTheme.Px(2f);
        Surfaces.Iron(new Rect(Mathf.Round(rect.center.x - width / 2f), rect.yMax - height, width, height), 0.9f, 0f);
        return text;
    }

    private static TextEditor GetEditor(int control) =>
        control == 0 ? null : (TextEditor)GUIUtility.GetStateObject(typeof(TextEditor), control);
}
