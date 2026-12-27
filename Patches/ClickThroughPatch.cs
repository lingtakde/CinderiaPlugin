using FairyGUI;
using HarmonyLib;
using UnityEngine;
using CinderiaPlugin.UI;

namespace CinderiaPlugin.Patches;

// 游戏界面自己检测鼠标点到了什么，不处理的话，菜单盖住的按钮仍会被点中。命中舞台本身就相当于什么都没点到。
[HarmonyPatch(typeof(Container), nameof(Container.HitTest), typeof(Vector2), typeof(bool))]
internal static class ClickThroughPatch
{
    [HarmonyPrefix]
    public static bool Prefix(Container __instance, ref DisplayObject __result)
    {
        if (__instance is not Stage || !CheatMenu.IsPointerOverMenu)
        {
            return true;
        }

        __result = __instance;
        return false;
    }
}
