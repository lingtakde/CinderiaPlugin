using Cysharp.Threading.Tasks;
using HarmonyLib;
using CinderiaPlugin.Features.Progression;

namespace CinderiaPlugin.Patches;

[HarmonyPatch(typeof(Rogue.Game), nameof(Rogue.Game.保存数据))]
internal static class SaveBlockPatch
{
    [HarmonyPrefix]
    public static bool Prefix(ref UniTask __result)
    {
        if (!SaveFeature.IsSavingBlocked)
        {
            return true;
        }

        __result = UniTask.CompletedTask;
        return false;
    }
}
