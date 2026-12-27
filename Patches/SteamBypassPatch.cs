using HarmonyLib;

namespace CinderiaPlugin.Patches;

[HarmonyPatch(typeof(Rogue.Game))]
internal static class SteamBypassPatch
{
    [HarmonyPatch("在编辑器内不连steam", MethodType.Getter)]
    [HarmonyPrefix]
    public static bool EditorNoSteam(ref bool __result)
    {
        __result = true;
        return false;
    }

    [HarmonyPatch("正式服", MethodType.Getter)]
    [HarmonyPrefix]
    public static bool OfficialServer(ref bool __result)
    {
        __result = false;
        return false;
    }

    [HarmonyPatch("正式服给NPC用", MethodType.Getter)]
    [HarmonyPrefix]
    public static bool OfficialServerNpc(ref bool __result)
    {
        __result = false;
        return false;
    }

    [HarmonyPatch("正式服给热度用", MethodType.Getter)]
    [HarmonyPrefix]
    public static bool OfficialServerHeat(ref bool __result)
    {
        __result = false;
        return false;
    }
}

[HarmonyPatch(typeof(SteamUtil), "是正式服")]
internal static class SteamUtilPatch
{
    [HarmonyPrefix]
    public static bool Prefix(ref bool __result)
    {
        __result = false;
        return false;
    }
}
