using HarmonyLib;
using Rogue;
using CinderiaPlugin.UI;

namespace CinderiaPlugin.Patches;

// 游戏使用新版 Input System，重置旧版输入无法拦截攻击，需要让游戏认为鼠标正停在它自己的界面上。
[HarmonyPatch(typeof(InputManager), "鼠标在UI上", MethodType.Getter)]
internal static class InputBlockPatch
{
    [HarmonyPostfix]
    public static void Postfix(ref bool __result)
    {
        __result |= CheatMenu.IsPointerOverMenu;
    }
}
