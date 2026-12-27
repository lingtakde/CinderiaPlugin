using UnityEngine;
using CinderiaPlugin.Core;
using CinderiaPlugin.Core.Logging;
using CinderiaPlugin.Features.Combat;
using CinderiaPlugin.Features.Combat.AutoBattle;
using CinderiaPlugin.Features.Spawning;
using CinderiaPlugin.UI.Theme;
using CinderiaPlugin.UI.Widgets;
using static CinderiaPlugin.UI.Widgets.Controls;

namespace CinderiaPlugin.UI.Pages;

internal sealed class CombatPage : MenuPage
{
    private const float ToggleHeight = 46f;
    private const float SwitchWidth = 42f;

    public override string Title => "战斗";

    public override string Description => "清怪、自动战斗与伤害";

    public override void Draw()
    {
        DrawShortcuts();
        DrawAutoBattle();
        DrawDamage();
    }

    private static void DrawShortcuts()
    {
        var combat = CheatApp.Features.Get<CombatFeature>();
        var buffs = CheatApp.Features.Get<BuffSpawnFeature>();
        using (Card("快捷操作", "完整的效果列表见“Buff”页"))
        {
            var (clear, kill) = Halves(Row(34f));
            if (Button(clear, combat.IsClearing ? "停止清怪" : "清除所有敌人", combat.IsClearing ? UiTheme.DangerButton : UiTheme.PrimaryButton))
            {
                combat.ToggleClearing();
            }

            if (Button(kill, "秒杀最近敌人")) combat.KillNearestEnemy();

            Space();
            switch (ButtonGrid(3, "添加无敌", "添加护盾", "移除临时 Buff"))
            {
                case 0:
                    buffs.Apply("无敌", 9999f, 1);
                    break;
                case 1:
                    buffs.ApplyShield();
                    break;
                case 2:
                    buffs.RemoveTemporary();
                    break;
            }
        }
    }

    private static void DrawAutoBattle()
    {
        var config = CheatApp.Config;
        using (Card("自动战斗", CheatApp.Features.Get<AutoBattleFeature>().Status))
        {
            // 开关整行都能点，行里的其他控件要先绘制，才能抢先收到点击。
            var row = Row(ToggleHeight);
            KeyBinding(BesideSwitch(row, 72f), config.AutoBattleKey);
            Toggle(row, "自动战斗", "自动寻找敌人并攻击，按方向键可随时手动走位", config.AutoBattle);
            Toggle("使用右键和主动技能", "关闭后只用左键普攻", config.AutoBattleUseCards);
            Toggle("使用求援", config.AutoBattleUseCards.Value ? "冷却好了就用" : "需要先开启上一项",
                config.AutoBattleUseSupport, config.AutoBattleUseCards.Value);
            Toggle("自动进下一关", "清场后领取奖励、捡道具并走向最近的出口，选卡由你决定", config.AutoBattleAdvance);
        }
    }

    private static void DrawDamage()
    {
        var config = CheatApp.Config;
        using (Card("伤害与冷却"))
        {
            Toggle("无冷却", "技能使用后立即可以再次使用", config.NoCooldown);
            var row = Row(ToggleHeight);
            var damage = config.CustomDamage.Value;
            if (NumberBox(BesideSwitch(row, 120f), "伤害", damage.ToString(), damage, out var typed))
            {
                config.CustomDamage.Value = Mathf.Max(NumberText.ToInt(typed), 0);
                LogBus.Info($"伤害: {config.CustomDamage.Value}");
            }

            Toggle(row, "自定义伤害", "你造成的伤害固定为右边的数值", config.DamageOverride);
        }
    }

    // 开关左侧的一块，用来放和这一项有关的控件。
    private static Rect BesideSwitch(Rect row, float width)
    {
        var slots = new RowSlots(row);
        slots.Take(SwitchWidth, gap: 14f);
        return slots.Take(width, 30f);
    }
}
