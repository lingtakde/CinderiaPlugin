using System.Linq;
using HarmonyLib;
using Rogue.Units;
using UnityEngine;
using CinderiaPlugin.Core;

namespace CinderiaPlugin.Patches;

// 小绿的魔力一满就会自动召唤狼，无限魔力下会变成每帧召唤，需要限制频率和数量。
[HarmonyPatch(typeof(小绿), nameof(小绿.能量满的时候召唤两只狼))]
internal static class WolfSummonPatch
{
    private const float Interval = 1f;
    private const int MaxPets = 10;

    private static float nextSummonTime;

    [HarmonyPrefix]
    public static bool Prefix()
    {
        if (!CheatApp.Config.InfiniteMana.Value)
        {
            return true;
        }

        if (Time.unscaledTime < nextSummonTime)
        {
            return false;
        }

        nextSummonTime = Time.unscaledTime + Interval;
        return GameAccess.GetEnemies().Count > 0
            && Baby.allFamiliars.Count(pet => pet && pet.Alive() && pet.data.HasLabel("宠物")) < MaxPets;
    }
}
