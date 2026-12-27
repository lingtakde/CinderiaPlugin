using System.Collections.Generic;
using HarmonyLib;
using Rogue;
using CinderiaPlugin.Core;

namespace CinderiaPlugin.Patches;

[HarmonyPatch(typeof(MagicCard_Manager), nameof(MagicCard_Manager.获取锁的道具))]
internal static class ItemUnlockPatch
{
    [HarmonyPostfix]
    public static void Postfix(ref HashSet<string> __result)
    {
        if (CheatApp.Config.UnlockAllItems.Value)
        {
            __result = new HashSet<string>();
        }
    }
}
