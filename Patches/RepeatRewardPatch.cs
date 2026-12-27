using HarmonyLib;
using CinderiaPlugin.Features.World;

namespace CinderiaPlugin.Patches;

// 游戏在这个方法里读取指定的奖励，读完就清空，因此要在每次进房间时重新指定。
[HarmonyPatch(typeof(Rogue.Game), "创建战斗相关内容")]
internal static class RepeatRewardPatch
{
    [HarmonyPrefix]
    public static void Prefix() => TeleportFeature.ApplyRepeatReward();
}
