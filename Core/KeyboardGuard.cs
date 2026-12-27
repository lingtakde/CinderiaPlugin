using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CinderiaPlugin.Core;

// 在菜单里打字时让游戏收不到键盘。移动、技能和界面快捷键都读取 Input System 的键盘状态，
// 把每次送来的状态清空，就相当于没有键被按下。菜单的输入框走系统的窗口消息，不受影响。
internal static class KeyboardGuard
{
    private const float ReleaseTimeout = 1f;

    private static bool isTyping;
    private static float releaseDeadline;

    // 打完字后要等所有键松开才放行，否则游戏会把结束输入的回车当成确认，把 Esc 当成暂停。
    public static bool IsActive { get; private set; }

    // 每帧调用。
    public static void SetTyping(bool value)
    {
        isTyping = value;
        if (value)
        {
            releaseDeadline = Time.unscaledTime + ReleaseTimeout;
            if (!IsActive) Start();
        }
        else if (IsActive && Time.unscaledTime > releaseDeadline)
        {
            Stop();
        }
    }

    private static void Start()
    {
        IsActive = true;
        InputSystem.onEvent += Filter;
        // 之后收不到松开的消息，先松开已经按住的键。
        if (Keyboard.current != null) InputSystem.ResetDevice(Keyboard.current);
    }

    private static void Stop()
    {
        IsActive = false;
        InputSystem.onEvent -= Filter;
    }

    private static unsafe void Filter(InputEventPtr input, InputDevice device)
    {
        if (device is not Keyboard keyboard || !input.IsA<StateEvent>()) return;

        if (!isTyping && keyboard.anyKey.ReadValueFromEvent(input) == 0f)
        {
            Stop();
            return;
        }

        var state = StateEvent.From(input);
        UnsafeUtility.MemClear(state->state, state->stateSizeInBytes);
    }
}
