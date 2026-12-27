using System;
using Rogue;
using Rogue.Buffs;
using Rogue.Skills;
using Rogue.Units;
using UnityEngine;
using UnityEngine.AI;
using CinderiaPlugin.Core;
using CinderiaPlugin.Core.Logging;
using CinderiaPlugin.Features.World;

namespace CinderiaPlugin.Features.Combat.AutoBattle;

// 有敌人时接管移动、普攻和施法，清场后按设置前往下一关；过场或打开界面时把控制权还给玩家。
internal sealed class AutoBattleFeature : IFeature
{
    private const float MinimumBodyRadius = 0.3f;
    private const float ReachTolerance = 0.25f;
    private const float RangedFallbackDelay = 3f;
    private const float MissTimeout = 1.5f;
    private const float StepCloser = 0.4f;
    private const float DashInterval = 3f;
    private const float StruggleInterval = 0.2f;
    private const float RetryDelay = 1f;
    private const float ErrorWindow = 30f;
    private const int StuckLimit = 3;
    private const int ErrorLimit = 5;

    private readonly TargetSelector targets = new TargetSelector();
    private readonly PathFollower path = new PathFollower();
    private readonly CardCaster caster = new CardCaster();
    private readonly RoomAdvancer advancer = new RoomAdvancer();

    private bool isControlling;
    private Creep target;
    private string targetName;
    private bool isEngaged;
    private float lastHp;
    private float missTime;
    private float closerBy;
    private float lastRangedReady;
    private float nextDash;
    private float nextStruggle;
    private float lastErrorTime;
    private float resumeTime;
    private int errorCount;

    public string Name => "自动战斗";

    public string Status { get; private set; } = "未开启";

    public void Toggle()
    {
        var entry = CheatApp.Config.AutoBattle;
        entry.Value = !entry.Value;
        LogBus.Info($"自动战斗: {(entry.Value ? "开启" : "关闭")}");
    }

    public void Update()
    {
        if (!CheatApp.Config.AutoBattle.Value)
        {
            Release();
            Status = "未开启";
            return;
        }

        if (Time.unscaledTime < resumeTime)
        {
            return;
        }

        try
        {
            Step();
        }
        catch (Exception ex)
        {
            HandleError(ex);
        }
    }

    // 单位刚生成或正在销毁时偶尔会抛异常，稍后重试即可；短时间内反复出错才关闭。
    private void HandleError(Exception ex)
    {
        Release();
        Status = "出错，稍后重试";
        errorCount = Time.unscaledTime - lastErrorTime > ErrorWindow ? 1 : errorCount + 1;
        lastErrorTime = Time.unscaledTime;
        resumeTime = Time.unscaledTime + RetryDelay;
        if (errorCount < ErrorLimit)
        {
            LogBus.Warn($"自动战斗出错，{RetryDelay} 秒后重试: {ex}");
            return;
        }

        errorCount = 0;
        CheatApp.Config.AutoBattle.Value = false;
        LogBus.Error($"自动战斗连续出错，已关闭: {ex}");
    }

    private void Step()
    {
        var player = GameAccess.Player;
        var pauseReason = FindPauseReason(player);
        if (pauseReason != null)
        {
            Release();
            advancer.Hold();
            Status = pauseReason;
            return;
        }

        var selected = targets.Select(player.transform.position);
        if (!selected)
        {
            Advance(player);
            return;
        }

        advancer.Hold();
        if (selected != target)
        {
            SwitchTarget(selected);
        }

        isControlling = true;
        Fight(player);
    }

    private void Advance(Character player)
    {
        // 目标死亡后 target 可能已被销毁，只能按引用判断是否刚打完。
        if (!ReferenceEquals(target, null))
        {
            Release();
        }

        if (!CheatApp.Config.AutoBattleAdvance.Value)
        {
            Release();
            Status = "附近没有可攻击的敌人";
            return;
        }

        var goal = advancer.FindGoal(player);
        Status = advancer.Status;
        if (goal is not { } destination)
        {
            Release();
            return;
        }

        isControlling = true;
        WalkTo(player, destination);
        if (path.StuckCount >= StuckLimit)
        {
            path.Reset();
        }
    }

    private static string FindPauseReason(Character player)
    {
        var game = Rogue.Game.Inst;
        var waves = WavesManager.Inst;
        if (!player || !game || !game.input)
        {
            return "玩家未加载";
        }

        if (!waves)
        {
            return "当前场景没有战斗";
        }

        if (!player.Alive())
        {
            return "玩家已死亡";
        }

        if (Rogue.Game.进入下一关中 || CheatApp.Features.Get<TeleportFeature>().IsTeleporting)
        {
            return "正在切换场景";
        }

        if (waves.过场中 || waves.boss死亡演出中 || player.isSystemForce || !game.input.enabled)
        {
            return "过场中，暂停";
        }

        if (!InputManager.处于战斗界面 || global::UI.UI_对话气泡.对话中)
        {
            return "正在查看界面，暂停";
        }

        return game.禁止主角战斗 ? "当前不能战斗" : null;
    }

    private void SwitchTarget(Creep selected)
    {
        target = selected;
        targetName = selected.data.GetDisplayName();
        isEngaged = false;
        lastHp = selected.hp本地预测是这个数;
        missTime = 0f;
        closerBy = 0f;
        path.Reset();
    }

    private void Fight(Character player)
    {
        TrackDamage();
        Struggle(player);

        var casting = player.castingSkill;
        if (caster.UpdateHold(player) || IsBusyCasting(player))
        {
            ReleaseLightAttack();
            CardCaster.AimAt(player, casting, target);
            Stand(player);
            Status = $"正在施放技能：{targetName}";
            return;
        }

        var position = player.transform.position;
        var bodyRadius = Mathf.Max(target.data.modelRange, MinimumBodyRadius);
        var distance = (target.transform.position - position).XOZ().magnitude;
        var isClear = HasClearLine(position, distance);

        // 打不到时逐步靠近，等同于把攻击距离缩短。
        var gap = distance - bodyRadius + closerBy;
        var isOnTop = distance <= bodyRadius * 0.5f;

        var lightSkill = player.左键_获取技能();
        var lightReach = lightSkill ? AttackReach.EstimateLightAttack(player, lightSkill) : AttackReach.Melee;
        var isLightInReach = isClear && (isOnTop || gap <= lightReach + (isEngaged ? ReachTolerance : 0f));

        var rangedReach = 0f;
        var useCards = CheatApp.Config.AutoBattleUseCards.Value;
        var ranged = useCards ? caster.FindSustainedRanged(out rangedReach) : null;
        if (ranged && ranged.Ready())
        {
            lastRangedReady = Time.time;
        }

        var slot = useCards && isClear ? caster.FindReady(isOnTop ? 0f : gap, isLightInReach, ranged) : -1;
        if (slot >= 0)
        {
            isEngaged = true;
            ReleaseLightAttack();
            Stand(player);
            if (caster.TryCast(player, target, slot, IsSustained(slot, ranged)))
            {
                Status = $"正在施放技能：{targetName}";
            }

            CountMiss(player);
            return;
        }

        // 换弹等短暂间隙留在原地，长时间用不了右键时改用普攻。
        var isWaitingForRanged = ranged
            && isClear
            && gap <= rangedReach
            && Time.time - lastRangedReady < RangedFallbackDelay;
        if (isLightInReach)
        {
            isEngaged = true;
            Stand(player);
            PressLightAttack(player, lightSkill);
            CountMiss(player);
            Status = $"正在攻击：{targetName}";
        }
        else if (isWaitingForRanged)
        {
            ReleaseLightAttack();
            CardCaster.AimAt(player, ranged.skills[0], target);
            Stand(player);
            Status = $"等待右键可用：{targetName}";
        }
        else
        {
            isEngaged = false;
            ReleaseLightAttack();
            Approach(player);
        }
    }

    private static bool IsSustained(int slot, MagicCard ranged)
    {
        return ranged && MagicCard_Manager.Inst.装备栏列表[slot] == ranged;
    }

    // 普攻可以被下一次攻击接上，其余技能要等到能再次攻击时才算结束。
    private static bool IsBusyCasting(Character player)
    {
        var skill = player.castingSkill;
        return skill && skill.casting && !skill.isLeftMouse && !player.AllowPlayerAttack(false, false);
    }

    // 敌人在地图外（例如飞在空中）时无法用导航网格判断遮挡，视为没有遮挡。
    private bool HasClearLine(Vector3 position, float distance)
    {
        return distance < 1f
            || path.StuckCount > 1
            || !NavMesh.SamplePosition(target.transform.position, out var hit, 0.5f, NavMesh.AllAreas)
            || !MapUtils.直线上是否有障碍(position, hit.position);
    }

    private void PressLightAttack(Character player, Skill lightSkill)
    {
        var casting = player.castingSkill;
        var isLightCasting = casting && casting.casting && casting.isLeftMouse;
        CardCaster.AimAt(player, isLightCasting ? casting : lightSkill, target);

        // 蓄力普攻要在蓄满后松手，否则会一直蓄到上限时间。
        if (isLightCasting && casting is 主动瞄准 && !CardCaster.NeedsHold(casting) && !player.AllowPlayerAttack(true, false))
        {
            ReleaseLightAttack();
            return;
        }

        InputManager._onLightAttack = Time.unscaledTime + Rogue.Game.ConfigFloat("普攻队列时间");
        InputManager._onLightAttackPressing = true;
    }

    private static void ReleaseLightAttack()
    {
        InputManager._onLightAttack = 0f;
        InputManager._onLightAttackPressing = false;
    }

    private void Approach(Character player)
    {
        CardCaster.AimAt(player, player.LightAttack, target);
        Status = $"正在接近：{targetName}";
        WalkTo(player, target.transform.position);
        if (path.StuckCount >= StuckLimit)
        {
            targets.Exclude(target);
            path.Reset();
        }
    }

    // 玩家按着方向键时听玩家的，否则沿路径走，被卡住时冲刺一次。
    private void WalkTo(Character player, Vector3 destination)
    {
        var manual = InputManager.当前移动输入方向();
        if (manual != Vector3.zero)
        {
            path.StopTracking();
            player.SetMoveDirection(manual);
            Status = "手动移动中";
            return;
        }

        var position = player.transform.position;
        player.SetMoveDirection(path.GetDirection(position, destination));
        if (path.CheckStuck(position, player.AllowPlayerMove())
            && path.StuckCount == 1
            && Time.unscaledTime >= nextDash)
        {
            nextDash = Time.unscaledTime + DashInterval;
            var dashUntil = Time.unscaledTime + 0.1f;
            player.Dash(ref dashUntil);
        }
    }

    // 玩家按着方向键时，移动始终听玩家的。
    private void Stand(Character player)
    {
        path.StopTracking();
        player.SetMoveDirection(InputManager.当前移动输入方向());
    }

    private void TrackDamage()
    {
        var hp = target.hp本地预测是这个数;
        if (hp < lastHp)
        {
            missTime = 0f;
        }

        lastHp = hp;
    }

    // 攻击距离是估算值，持续攻击却没有造成伤害说明站得太远。
    private void CountMiss(Character player)
    {
        // 眩晕或被击退时本来就打不出攻击。
        if (!player.AllowPlayerAttackBase())
        {
            return;
        }

        missTime += Time.deltaTime;
        if (missTime < MissTimeout)
        {
            return;
        }

        missTime = 0f;
        closerBy += StepCloser;
        if (closerBy > AttackReach.Melee + target.data.modelRange + MinimumBodyRadius)
        {
            targets.Exclude(target);
            closerBy = 0f;
        }
    }

    private void Struggle(Character player)
    {
        if (Time.unscaledTime < nextStruggle
            || !(player.GetBuffs().GetBuffSelfByScript("缠绕主角") is 缠绕主角 binding)
            || !binding)
        {
            return;
        }

        nextStruggle = Time.unscaledTime + StruggleInterval;
        binding.尝试挣脱((target.transform.position - player.transform.position).XOZ().normalized, out _);
    }

    private void Release()
    {
        if (!isControlling)
        {
            return;
        }

        isControlling = false;
        target = null;
        path.Reset();
        caster.Release();
        ReleaseLightAttack();
        InputManager.设置自动瞄准点(null);

        var player = GameAccess.Player;
        if (player)
        {
            player.SetMoveDirection(player.isSystemForce ? Vector3.zero : InputManager.当前移动输入方向());
        }
    }
}
