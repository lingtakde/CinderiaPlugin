using System;
using System.Collections.Generic;
using System.Linq;
using Rogue.Skills;
using Rogue.Skills.Affect;
using Rogue.Units;
using UnityEngine;

namespace CinderiaPlugin.Features.Combat.AutoBattle;

// 技能表的 castRange 大多是默认值 8，近战技能也不例外，所以要结合子弹的运动方式估算实际能打到的距离。
// 返回值从玩家中心算到敌人身体边缘。
internal static class AttackReach
{
    public const float Melee = 0.9f;
    public const float Ranged = 2.5f;

    private const float Maximum = 7f;
    private const float AroundSelf = 5f;
    private const float Gun = 5f;
    private const float Unknown = 3f;
    private const float DefaultCastRange = 8f;
    private const float UnlimitedCastRange = 100f;
    private const int MaxDepth = 3;

    private static readonly string[] AttachedOrbits = { "跟爹", "跟发射点", "跟攻击点", "直线跟爹" };

    public static float Estimate(Skill skill) => Estimate(skill, 0, false);

    // 普攻连招的每一段距离不同，按最短的一段站位，否则会有几段打空。
    public static float EstimateLightAttack(Character player, Skill skill)
    {
        var combo = player.连招Skills;
        return skill is 主动 active && combo.ContainsKey(active)
            ? combo.Keys.Where(step => step).Min(step => Estimate(step))
            : Estimate(skill);
    }

    // 找出真正会打出去的技能：升级后的替换技能，或者小黄弹夹里的下一发子弹。
    public static Skill Resolve(Skill skill)
    {
        skill = skill.替换到底技能;
        return FindGun(skill) is { } gun
            && skill.unit is 小黄 gunner
            && gunner.装弹列表.Count > 0
            && gun.换的技能.TryGetValue(gunner.装弹列表[gunner.子弹位置], out var shot)
            && shot
                ? shot
                : skill;
    }

    private static 枪找子弹 FindGun(Skill skill) => skill.affect.OfType<枪找子弹>().FirstOrDefault(gun => gun);

    private static float Estimate(Skill skill, int depth, bool castAtSelf)
    {
        skill = Resolve(skill);
        if (FindGun(skill))
        {
            return Gun;
        }

        var data = skill.data;
        var target = data.target ?? string.Empty;
        var hasExplicitRange = data.castRange != DefaultCastRange && data.castRange < UnlimitedCastRange;

        if (TryParseOffset(target, out var offset))
        {
            return offset < 1f ? Ranged : Mathf.Min(offset + 0.8f, Maximum);
        }

        // 埋在脚下的地雷和炮台。
        if (data.castRange < 1f)
        {
            return Unknown;
        }

        castAtSelf = target == "自己" || castAtSelf && target == "默认";
        var bullet = skill.bulletData;
        var orbit = bullet?.orbitScript ?? string.Empty;

        // “直接命中”只是占位子弹，伤害来自子技能。
        if (bullet == null || orbit.StartsWith("直接命中", StringComparison.Ordinal))
        {
            if (hasExplicitRange && !castAtSelf)
            {
                return Mathf.Min(data.castRange, Maximum);
            }

            var children = depth < MaxDepth ? skill.childSkills.Where(child => child).ToList() : new List<Skill>();
            if (children.Count > 0)
            {
                return children.Min(child => Estimate(child, depth + 1, castAtSelf));
            }

            return castAtSelf ? AroundSelf : Unknown;
        }

        var isAttached = AttachedOrbits.Any(prefix => orbit.StartsWith(prefix, StringComparison.Ordinal));
        if (castAtSelf)
        {
            var radius = ParseRadius(bullet.prefeb);
            return radius > 0f ? Mathf.Min(radius * 0.7f, AroundSelf) : isAttached ? 1.5f : AroundSelf;
        }

        if (isAttached && bullet.range < 2f)
        {
            return hasExplicitRange ? Mathf.Min(data.castRange, Maximum) : Melee;
        }

        var limit = data.castRange < UnlimitedCastRange ? data.castRange : Gun + 0.5f;
        if (bullet.range >= 1f)
        {
            limit = Mathf.Min(limit, bullet.range);
        }
        else if (orbit.StartsWith("直线", StringComparison.Ordinal) && bullet.speed > 0f && bullet.duration > 0f)
        {
            limit = Mathf.Min(limit, bullet.speed * bullet.duration);
        }

        return Mathf.Min(limit * 0.9f, Maximum);
    }

    private static bool TryParseOffset(string target, out float offset)
    {
        offset = 0f;
        return (target.StartsWith("前方", StringComparison.Ordinal) || target.StartsWith("距离", StringComparison.Ordinal))
            && float.TryParse(target.Substring(2), out offset);
    }

    // 圆形范围的预制体用半径命名，例如“圆2.8”。
    private static float ParseRadius(string prefab)
    {
        return prefab != null
            && prefab.StartsWith("圆", StringComparison.Ordinal)
            && float.TryParse(prefab.Substring(1), out var radius)
                ? radius
                : 0f;
    }
}
