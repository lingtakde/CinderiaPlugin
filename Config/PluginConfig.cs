using BepInEx.Configuration;
using UnityEngine;

namespace CinderiaPlugin.Config;

internal sealed class PluginConfig
{
    public ConfigEntry<bool> GodMode { get; }
    public ConfigEntry<bool> NoCooldown { get; }
    public ConfigEntry<bool> FreeCards { get; }
    public ConfigEntry<bool> DamageOverride { get; }
    public ConfigEntry<int> CustomDamage { get; }
    public ConfigEntry<bool> AutoBattle { get; }
    public ConfigEntry<bool> AutoBattleUseCards { get; }
    public ConfigEntry<bool> AutoBattleUseSupport { get; }
    public ConfigEntry<bool> AutoBattleAdvance { get; }
    public ConfigEntry<KeyCode> AutoBattleKey { get; }
    public ConfigEntry<bool> InfiniteMana { get; }
    public ConfigEntry<bool> UnlockAllItems { get; }
    public ConfigEntry<string> FixedReward { get; }
    public ConfigEntry<bool> RepeatReward { get; }
    public ConfigEntry<bool> EspEnabled { get; }
    public ConfigEntry<float> EspBoxScale { get; }
    public ConfigEntry<int> EspNameFontSize { get; }
    public ConfigEntry<string> FavoriteCards { get; }
    public ConfigEntry<bool> UsableCardsOnly { get; }
    public ConfigEntry<bool> UpgradedRunesOnly { get; }
    public ConfigEntry<Vector2> MenuPosition { get; }
    public ConfigEntry<float> MenuScale { get; }
    public ConfigEntry<bool> MenuDetails { get; }
    public ConfigEntry<bool> MenuAnimations { get; }
    public ConfigEntry<bool> MenuClickEffects { get; }
    public ConfigEntry<int> MenuGlow { get; }

    public PluginConfig(ConfigFile file)
    {
        GodMode = file.Bind("作弊", "GodMode", false, "上帝模式（无敌）");
        NoCooldown = file.Bind("作弊", "NoCooldown", false, "无冷却");
        FreeCards = file.Bind("作弊", "FreeCards", false, "免费魔法卡");
        DamageOverride = file.Bind("战斗", "DamageOverride", false, "启用自定义伤害覆盖");
        CustomDamage = file.Bind("战斗", "CustomDamage", 2077, "自定义伤害数值");
        AutoBattle = file.Bind("自动战斗", "AutoBattle", false, "自动索敌、寻路和攻击");
        AutoBattleUseCards = file.Bind("自动战斗", "UseCards", true, "自动战斗时使用右键和主动技能");
        AutoBattleUseSupport = file.Bind("自动战斗", "UseSupport", false, "自动战斗时使用求援");
        AutoBattleAdvance = file.Bind("自动战斗", "AutoAdvance", true, "清场后自动领取奖励并前往下一关");
        AutoBattleKey = file.Bind("自动战斗", "ToggleKey", KeyCode.F8, "开关自动战斗的快捷键");
        InfiniteMana = file.Bind("玩家", "InfiniteMana", false, "无限魔力");

        UnlockAllItems = file.Bind("进度", "UnlockAllItems", false, "解锁全物品（不修改存档，关闭后恢复）");
        FixedReward = file.Bind("传送", "FixedReward", "宝箱", "每关都出的奖励");
        RepeatReward = file.Bind("传送", "RepeatReward", false, "每个战斗房都出指定的奖励");

        EspEnabled = file.Bind("视觉", "EspEnabled", false, "启用敌人方框 ESP");
        EspBoxScale = file.Bind("视觉", "EspBoxScale", 1f, "ESP 方框缩放，1 为贴合模型");
        EspNameFontSize = file.Bind("视觉", "EspNameFontSize", 24, "ESP 名称字号");

        FavoriteCards = file.Bind("收藏", "FavoriteCards", "", "收藏的卡牌，编号之间用英文逗号隔开，需要多张时写成“编号*数量”");
        UsableCardsOnly = file.Bind("界面", "UsableCardsOnly", true, "符文、技能和全部卡牌列表只显示当前角色能用的");
        UpgradedRunesOnly = file.Bind("界面", "UpgradedRunesOnly", false, "符文列表只显示强化版（名称带“+”的）");
        MenuPosition = file.Bind("界面", "MenuPosition", new Vector2(-1f, -1f), "菜单左上角在屏幕上的位置（像素），拖动后自动保存，负数表示默认位置");
        MenuScale = file.Bind(
            "界面",
            "MenuScale",
            1f,
            new ConfigDescription("菜单缩放，在按屏幕高度自动缩放的基础上再乘以该值", new AcceptableValueRange<float>(0.5f, 2f)));
        MenuDetails = file.Bind("界面", "MenuDetails", true, "用着色器绘制烟熏玻璃、烧红的铁面、夜林和光液，关闭后改用纯色");
        MenuAnimations = file.Bind("界面", "MenuAnimations", true, "启用开关菜单的火线、切页和悬停动画、立绘呼吸与平滑滚动，暂停游戏时仍然有效");
        MenuClickEffects = file.Bind("界面", "MenuClickEffects", true, "按下菜单控件时溅开火星，需要开启材质细节、界面动效和辉光");
        MenuGlow = file.Bind("界面", "MenuGlow", 100,
            new ConfigDescription("菜单辉光强度（百分比），设为 0 关闭所有发光效果", new AcceptableValueRange<int>(0, 100)));
    }
}
