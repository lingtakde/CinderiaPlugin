using HarmonyLib;
using Rogue.Skills;
using Rogue.Units;
using CinderiaPlugin.Core;

namespace CinderiaPlugin.Patches;

[HarmonyPatch(typeof(Skill), nameof(Skill.进cd))]
internal static class SkillCooldownPatch
{
    [HarmonyPostfix]
    public static void Postfix(Skill 要cd的技能)
    {
        if (!CheatApp.Config.NoCooldown.Value || !(要cd的技能.unit is Character))
        {
            return;
        }

        要cd的技能.cooldown = 要cd的技能.setCd;
        要cd的技能.充能次数 = 要cd的技能.充能上限;
        要cd的技能.清空本次冷却总时长();

        var card = 要cd的技能.magicCard;
        if (card)
        {
            card.回满状态();
            card.强制间隔冷却 = 0f;
        }
    }
}
