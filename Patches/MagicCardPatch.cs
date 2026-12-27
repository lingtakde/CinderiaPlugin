using HarmonyLib;
using Rogue;
using CinderiaPlugin.Core;

namespace CinderiaPlugin.Patches;

[HarmonyPatch(typeof(MagicCard))]
internal static class MagicCardPatch
{
    // 只在开启时改写参数，关闭时必须保留游戏自身的免费施放。
    [HarmonyPatch(nameof(MagicCard.使用))]
    [HarmonyPrefix]
    public static void UsePrefix(ref bool 免费使用)
    {
        if (CheatApp.Config.FreeCards.Value)
        {
            免费使用 = true;
        }
    }

    [HarmonyPatch(nameof(MagicCard.使用))]
    [HarmonyPostfix]
    public static void UsePostfix(MagicCard __instance)
    {
        if (CheatApp.Config.FreeCards.Value)
        {
            __instance.回满状态();
        }
    }

    // 施放前的魔力检查读取该属性，不处理的话魔力不足时仍无法免费施放。
    [HarmonyPatch(nameof(MagicCard.这次能免费), MethodType.Getter)]
    [HarmonyPostfix]
    public static void CanUseForFreePostfix(ref bool __result)
    {
        __result |= CheatApp.Config.FreeCards.Value;
    }
}
