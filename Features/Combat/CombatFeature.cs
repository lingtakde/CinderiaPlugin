using System;
using System.Linq;
using Rogue;
using Rogue.Skills;
using Rogue.Units;
using UnityEngine;
using CinderiaPlugin.Core;
using CinderiaPlugin.Core.Logging;

namespace CinderiaPlugin.Features.Combat;

internal sealed class CombatFeature : IFeature
{
    private const float LethalDamage = 1e9f;
    private const float SweepInterval = 0.1f;
    private const float SweepStallTimeout = 10f;

    private static bool isDealingLethalDamage;

    private float nextSweepTime;
    private float lastKillTime;
    private int killCount;

    public string Name => "战斗";

    public bool IsClearing { get; private set; }

    // 秒杀和清怪的伤害不应被“自定义伤害”改写。
    public static bool ShouldOverrideDamage(Unit attacker, Unit target)
    {
        return CheatApp.Config.DamageOverride.Value
            && !isDealingLethalDamage
            && attacker is Character
            && target is not Character;
    }

    public void Update()
    {
        if (!IsClearing || Time.unscaledTime < nextSweepTime)
        {
            return;
        }

        nextSweepTime = Time.unscaledTime + SweepInterval;
        Sweep();
    }

    public void KillNearestEnemy()
    {
        var player = GameAccess.Player;
        if (!player)
        {
            LogBus.Warn("击杀失败: 玩家未加载");
            return;
        }

        var enemy = GameAccess.GetEnemies()
            .OrderBy(creep => (creep.transform.position - player.transform.position).sqrMagnitude)
            .FirstOrDefault();
        if (!enemy)
        {
            LogBus.Info("没有可击杀的敌人");
            return;
        }

        var enemyName = enemy.data.id;
        if (Strike(player, enemy))
        {
            LogBus.Info($"已击杀敌人: {enemyName}");
        }
        else
        {
            LogBus.Warn($"{enemyName} 未死亡，可能有锁血机制，请再试一次");
        }
    }

    public void ToggleClearing()
    {
        if (IsClearing)
        {
            StopClearing("清怪已停止");
            return;
        }

        if (!GameAccess.Player)
        {
            LogBus.Warn("清怪失败: 玩家未加载");
            return;
        }

        IsClearing = true;
        killCount = 0;
        nextSweepTime = 0f;
        lastKillTime = Time.unscaledTime;
        LogBus.Info("正在清除所有敌人...");
    }

    private void Sweep()
    {
        var player = GameAccess.Player;
        if (!player)
        {
            StopClearing("清怪已中断: 玩家未加载");
            return;
        }

        var enemies = GameAccess.GetEnemies();
        foreach (var enemy in enemies)
        {
            if (enemy && enemy.Alive() && Strike(player, enemy))
            {
                killCount++;
                lastKillTime = Time.unscaledTime;
            }
        }

        // 战斗未结束时后续波次还会刷怪，需要继续清理。
        var waves = WavesManager.Inst;
        if (enemies.Count == 0 && (!waves || !waves.战斗中))
        {
            StopClearing("清怪完成");
        }
        else if (Time.unscaledTime - lastKillTime > SweepStallTimeout)
        {
            StopClearing($"清怪超时，仍有 {GameAccess.GetEnemies().Count} 个敌人存活");
        }
    }

    private void StopClearing(string reason)
    {
        IsClearing = false;
        LogBus.Info($"{reason}（共击杀 {killCount} 个）");
    }

    private static bool Strike(Character player, Creep enemy)
    {
        // 击杀结算会读取 context.skill.data，伤害必须带上玩家的真实技能，否则会抛出空引用。
        var skill = FindPlayerSkill();
        if (!skill)
        {
            LogBus.Warn("无法造成伤害: 玩家没有可用技能");
            return false;
        }

        var context = Context.GetFromPool(skill, enemy);
        context.unit = player;
        context.伤害 = LethalDamage;
        context.暴击伤害 = 1f;
        context.真实伤害 = true;
        context.属性 = player.GetAttributes().Clone();

        var enemyId = enemy.data.id;
        var hpBefore = enemy.hp本地预测是这个数;
        isDealingLethalDamage = true;
        try
        {
            enemy.TakeDamage(context, player.transform.position);
        }
        catch (Exception ex)
        {
            LogBus.Error($"对 {enemyId} 造成伤害时有卡牌效果出错，改为直接完成击杀结算: {ex}");
            if (enemy)
            {
                FinishInterruptedStrike(player, enemy, context, hpBefore);
            }
        }
        finally
        {
            isDealingLethalDamage = false;
        }

        return !enemy || !enemy.Alive();
    }

    // 部分卡牌的命中效果只考虑了子弹造成的伤害，遇到菜单的伤害会抛异常，使血量归零的敌人留在场上。
    // 这里按 Unit.完成本次受伤 的顺序补完剩余步骤。
    private static void FinishInterruptedStrike(Character player, Creep enemy, Context context, float hpBefore)
    {
        try
        {
            if (enemy.hp本地预测是这个数 <= 0f && enemy.Alive())
            {
                enemy.GetEvents().单位死亡前Event?.Invoke();
                if (!enemy.IsUndying())
                {
                    var attackPosition = player.transform.position;
                    enemy.Die(context, attackPosition).Forget();
                    player.CmdDie(enemy.netId, attackPosition);
                    player.GetEvents().单位击杀时Event?.Invoke(context, enemy);
                }
            }
        }
        catch (Exception ex)
        {
            LogBus.Error($"补完击杀结算时出错: {ex}");
        }

        if (enemy)
        {
            player.CmdTakeDamage(enemy.netId, enemy.hp本地预测是这个数 - hpBefore);
        }
    }

    private static Skill FindPlayerSkill()
    {
        var manager = MagicCard_Manager.Inst;
        return manager
            ? manager.装备栏列表
                .Where(card => card)
                .SelectMany(card => card.skills)
                .FirstOrDefault(skill => skill && skill.data != null)
            : null;
    }
}
