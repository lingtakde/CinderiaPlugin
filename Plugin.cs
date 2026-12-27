using System;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using CinderiaPlugin.Core;
using CinderiaPlugin.Core.Logging;
using CinderiaPlugin.Features.Combat;
using CinderiaPlugin.Features.Combat.AutoBattle;
using CinderiaPlugin.Features.Inventory;
using CinderiaPlugin.Features.Player;
using CinderiaPlugin.Features.Progression;
using CinderiaPlugin.Features.Spawning;
using CinderiaPlugin.Features.Visual;
using CinderiaPlugin.Features.Vfx;
using CinderiaPlugin.Features.World;
using CinderiaPlugin.UI;

namespace CinderiaPlugin;

[BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
public sealed class Plugin : BaseUnityPlugin
{
    internal static new ManualLogSource Logger;

    private void Awake()
    {
        Logger = base.Logger;

        CheatApp.Initialize(Logger, Config);

        CheatApp.Features.Register(new PlayerFeature());
        CheatApp.Features.Register(new AttributeFeature());
        CheatApp.Features.Register(new FieldFeature());
        CheatApp.Features.Register(new CombatFeature());
        CheatApp.Features.Register(new AutoBattleFeature());
        CheatApp.Features.Register(new InventoryFeature());
        CheatApp.Features.Register(new FavoriteFeature());
        CheatApp.Features.Register(new TeleportFeature());
        CheatApp.Features.Register(new ProgressFeature());
        CheatApp.Features.Register(new SaveFeature());
        CheatApp.Features.Register(new EspFeature());
        CheatApp.Features.Register(new VfxFeature());
        CheatApp.Features.Register(new ItemSpawnFeature());
        CheatApp.Features.Register(new RuneSpawnFeature());
        CheatApp.Features.Register(new SkillSpawnFeature());
        CheatApp.Features.Register(new BuffSpawnFeature());
        CheatApp.Features.Register(new EnemySpawnFeature());

        ApplyPatches();

        CheatMenu.Create();

        LogBus.Info("插件已加载");
    }

    // 逐个应用补丁：游戏更新导致某个目标失效时，其余功能和菜单仍可使用。
    private static void ApplyPatches()
    {
        foreach (var type in AccessTools.GetTypesFromAssembly(typeof(Plugin).Assembly))
        {
            try
            {
                CheatApp.Harmony.CreateClassProcessor(type).Patch();
            }
            catch (Exception ex)
            {
                LogBus.Error($"补丁 {type.Name} 应用失败: {ex}");
            }
        }
    }
}
