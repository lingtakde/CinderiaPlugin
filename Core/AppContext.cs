using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using CinderiaPlugin.Config;
using CinderiaPlugin.Core.Logging;
using CinderiaPlugin.Core.Runtime;

namespace CinderiaPlugin.Core;

internal static class CheatApp
{
    public static ManualLogSource Logger { get; private set; }

    public static Harmony Harmony { get; private set; }

    public static PluginConfig Config { get; private set; }

    public static FeatureRegistry Features { get; } = new FeatureRegistry();

    public static void Initialize(ManualLogSource logger, ConfigFile configFile)
    {
        Logger = logger;
        Harmony = new Harmony("com.cinderia.plugin");
        Config = new PluginConfig(configFile);
        LogBus.Initialize(logger);
    }
}
