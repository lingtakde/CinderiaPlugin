using System;
using System.Collections.Generic;
using System.Linq;
using Rogue;
using Rogue.Skills;
using Rogue.Skills.Shooter;
using Rogue.Units;
using UnityEngine;
using CinderiaPlugin.Core;

namespace CinderiaPlugin.Features.Combat.AutoBattle;

// 代替玩家按右键、技能键和求援键，包括蓄力技能的按住与松手。
internal sealed class CardCaster
{
    private const int RightSlot = 1;
    private const float AttackInterval = 1f;
    private const float SelfCastInterval = 5f;
    private const float CastWaitTimeout = 1.5f;
    private const float HoldTimeout = 4f;
    private const float RightHoldDuration = 0.3f;

    // 开着“无冷却”时卡牌随时可用，限制每张卡的间隔才能轮流使用所有技能。
    private readonly float[] nextUse = new float[8];

    private int nextSlot;
    private int waitingSlot = -1;
    private float waitingSince;

    private MagicCard heldCard;
    private float heldSince;
    private float rightHeldUntil;

    private static IReadOnlyList<MagicCard> Cards =>
        MagicCard_Manager.Inst ? MagicCard_Manager.Inst.装备栏列表 : (IReadOnlyList<MagicCard>)Array.Empty<MagicCard>();

    // 右键不耗资源、几乎没有冷却且打得远的角色（小黄、小紫）以右键为主要攻击，应当保持距离。
    public MagicCard FindSustainedRanged(out float reach)
    {
        reach = 0f;
        var card = Cards.ElementAtOrDefault(RightSlot);
        if (!IsUsableKind(card) || card.data.kind != "右键" || card.cost > 0f || card.skills[0].setCd >= 0.5f)
        {
            return null;
        }

        reach = AttackReach.Estimate(card.skills[0]);
        return reach > AttackReach.Ranged ? card : null;
    }

    // 返回现在能用、而且能打到目标的卡牌所在栏位，没有则返回 -1。
    public int FindReady(float gap, bool isLightAttackInReach, MagicCard sustainedRanged)
    {
        var cards = Cards;
        var skillCount = Mathf.Min(cards.Count, nextUse.Length) - RightSlot - 1;
        for (var i = 0; i < skillCount; i++)
        {
            var slot = RightSlot + 1 + (nextSlot + i) % skillCount;
            if (CanUse(slot))
            {
                return slot;
            }
        }

        // 耗资源的右键（小红的飞刀）只在够不着敌人时使用，把能量留给技能。
        var right = cards.ElementAtOrDefault(RightSlot);
        var isRightWorthwhile = right && (right == sustainedRanged || !isLightAttackInReach || right.cost <= 0f);
        return isRightWorthwhile && CanUse(RightSlot) ? RightSlot : -1;

        bool CanUse(int slot)
        {
            var card = cards[slot];
            return IsUsableKind(card)
                && Time.unscaledTime >= nextUse[slot]
                && card.Ready()
                && gap <= AttackReach.Estimate(card.skills[0]);
        }
    }

    public bool TryCast(Character player, Creep target, int slot, bool isSustained)
    {
        if (waitingSlot != slot)
        {
            waitingSlot = slot;
            waitingSince = Time.unscaledTime;
        }

        // 与游戏处理按键的顺序一致：先取消普攻后摇，再检查能否施放。
        if (player.AllowPlayerMove() && player.castingSkill && player.castingSkill.casting)
        {
            player.castingSkill.Interrupt("攻击打断");
        }

        var card = Cards[slot];
        if (!player.AllowPlayerAttack(false, card.data.kind == "技能") && !card.data.keyward.Contains("随时能放"))
        {
            // 迟迟放不出来就先跳过这张卡，避免站着不动。
            if (Time.unscaledTime - waitingSince > CastWaitTimeout)
            {
                nextUse[slot] = Time.unscaledTime + SelfCastInterval;
                waitingSlot = -1;
            }

            return false;
        }

        waitingSlot = -1;
        nextSlot = slot >= RightSlot + 1 ? slot - RightSlot : nextSlot;

        var skill = card.skills[0];
        var isSelfCast = card.data.kind == "求援" || skill.data.target == "自己";
        nextUse[slot] = Time.unscaledTime + (isSustained ? 0f : isSelfCast ? SelfCastInterval : AttackInterval);

        var direction = (target.DamagePosition() - player.transform.position).XOZ();
        if (direction.sqrMagnitude > 0.0001f)
        {
            player.SetForwardNow(direction.normalized);
        }

        AimAt(player, skill, target, isStarting: true);
        card.onPressing = true;
        if (isSustained)
        {
            // 小紫的狂热值要右键处于按住状态才会持续增长。
            InputManager._onHeavyAttackPressing = true;
            rightHeldUntil = Time.unscaledTime + RightHoldDuration;
        }
        else
        {
            heldCard = card;
            heldSince = Time.unscaledTime;
        }

        card.使用(false, false);
        return true;
    }

    // 处理松手，仍需要按住时返回 true。
    public bool UpdateHold(Character player)
    {
        if (rightHeldUntil > 0f && Time.unscaledTime > rightHeldUntil)
        {
            ReleaseRight();
        }

        if (heldCard)
        {
            var skill = player.castingSkill;
            if (skill
                && !skill.isLeftMouse
                && NeedsHold(skill)
                && Time.unscaledTime - heldSince < HoldTimeout)
            {
                return true;
            }

            heldCard.onPressing = false;
        }

        heldCard = null;
        return false;
    }

    public void Release()
    {
        if (heldCard)
        {
            heldCard.onPressing = false;
        }

        heldCard = null;
        waitingSlot = -1;
        ReleaseRight();
    }

    // 蓄力技能要等蓄满再松手；提前松手会降低威力，早于起手时间还会直接取消。
    public static bool NeedsHold(主动 skill)
    {
        if (!skill.casting)
        {
            return false;
        }

        switch (skill)
        {
            case 主动瞄准 aim:
                var script = aim.data.script;
                return aim.已蓄力时间 <= (script.GetFloatByName("起手") ?? 0f)
                    || script.GetFloatByName("蓄满") > 0f && !aim.蓄力满
                    || IsDragged(aim) && aim.已蓄力时间 < 0.15f;
            case 主动引导 _:
                return true;
            default:
                return false;
        }
    }

    // 与游戏锁定目标时的规则一致：直线子弹瞄准受击点，其余瞄准脚下。
    public static void AimAt(Character player, Skill skill, Creep target, bool isStarting = false)
    {
        if (!skill)
        {
            InputManager.设置自动瞄准点(target.DamagePosition());
            return;
        }

        skill = AttackReach.Resolve(skill);
        var bullet = skill.bulletData;
        var point = bullet == null || 射击.判定bullet为直线(bullet) ? target.DamagePosition() : target.transform.position;

        // 从起点拖到终点的技能，两点重合时没有方向，让起点落在目标身前、终点落在目标身后。
        if (IsDragged(skill))
        {
            var direction = (point - player.transform.position).XOZ().normalized;
            point += direction * (isStarting ? -1.5f : 1.5f);
        }

        InputManager.设置自动瞄准点(point);
    }

    private static bool IsDragged(Skill skill) => skill.data.indicatorType?.StartsWith("兰博大", StringComparison.Ordinal) == true;

    // 举盾是防御动作，解除冰箱会白白浪费保护时间，都不自动使用。
    private static bool IsUsableKind(MagicCard card)
    {
        return card
            && card.data != null
            && card.skills.Count > 0
            && card.skills[0]
            && !card.data.keyward.Contains("主角冻结时也能放")
            && card.data.kind switch
            {
                "右键" => card.skills[0] is not 主动架盾,
                "技能" => true,
                "求援" => CheatApp.Config.AutoBattleUseSupport.Value,
                _ => false
            };
    }

    private void ReleaseRight()
    {
        if (rightHeldUntil <= 0f)
        {
            return;
        }

        // 小紫进入狂热时会换掉右键的卡并沿用按住状态，所以按栏位而不是按卡来松手。
        rightHeldUntil = 0f;
        InputManager._onHeavyAttackPressing = false;
        var right = Cards.ElementAtOrDefault(RightSlot);
        if (right)
        {
            right.onPressing = false;
        }
    }
}
