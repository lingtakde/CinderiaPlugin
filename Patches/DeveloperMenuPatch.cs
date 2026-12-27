using HarmonyLib;
using UI;
using CinderiaPlugin.Features.Progression;

namespace CinderiaPlugin.Patches;

// 游戏每帧都会把开发者界面强制隐藏。不直接打开它的测试模式，因为那会连带启用一批调试快捷键，和菜单键、技能键冲突。
[HarmonyPatch(typeof(UI_主界面), "测试模式")]
internal static class DeveloperMenuPatch
{
    private const int Expanded = 0;
    private const int Hidden = 2;

    [HarmonyPrefix]
    public static bool Prefix()
    {
        if (!ProgressFeature.IsDeveloperMenuOpen)
        {
            return true;
        }

        if (UI_开发者界面.c开发者界面 == Hidden)
        {
            UI_开发者界面.c开发者界面 = Expanded;
            UI_开发者界面.设置开发者界面显示();
        }

        return false;
    }
}
