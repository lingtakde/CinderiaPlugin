using HarmonyLib;
using Rogue.Skills;
using Rogue.Units;
using CinderiaPlugin.Core;
using CinderiaPlugin.Features.Combat;

namespace CinderiaPlugin.Patches;

[HarmonyPatch(typeof(Unit), nameof(Unit.TakeDamage))]
internal static class UnitDamagePatch
{
    [HarmonyPrefix]
    public static bool Prefix(Unit __instance, ref Context contextSource)
    {
        if (__instance is Character)
        {
            return !CheatApp.Config.GodMode.Value;
        }

        if (CombatFeature.ShouldOverrideDamage(contextSource.unit, __instance))
        {
            contextSource.伤害 = CheatApp.Config.CustomDamage.Value;
        }

        return true;
    }
}

// 上面改的是基础伤害，之后还会乘攻击力、暴击、护甲等系数。这里把结算结果固定下来，结果为 0（闪避、免疫）时保持不变。
[HarmonyPatch(typeof(Unit), "BeforeTakeDamage")]
internal static class FinalDamagePatch
{
    [HarmonyPostfix]
    public static void Postfix(Unit __instance, ref Context context, ref float __result)
    {
        if (__result > 0f && CombatFeature.ShouldOverrideDamage(context.unit, __instance))
        {
            __result = CheatApp.Config.CustomDamage.Value;
        }
    }
}
