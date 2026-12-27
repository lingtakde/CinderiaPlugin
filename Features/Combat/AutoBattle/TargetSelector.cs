using System.Collections.Generic;
using System.Linq;
using Rogue.Units;
using UnityEngine;
using CinderiaPlugin.Core;

namespace CinderiaPlugin.Features.Combat.AutoBattle;

internal sealed class TargetSelector
{
    private const float ScanInterval = 0.25f;
    private const float SwitchAdvantage = 2f;
    private const float ExcludeDuration = 5f;

    private readonly Dictionary<Creep, float> excludedUntil = new Dictionary<Creep, float>();

    private Creep current;
    private float nextScan;

    public Creep Select(Vector3 position)
    {
        var isCurrentValid = IsSelectable(current);
        if (Time.unscaledTime < nextScan && (isCurrentValid || ReferenceEquals(current, null)))
        {
            return current;
        }

        nextScan = Time.unscaledTime + ScanInterval;
        var candidates = GameAccess.GetEnemies().Where(IsSelectable).ToList();
        if (candidates.Count == 0)
        {
            excludedUntil.Clear();
            return current = null;
        }

        // 够不着的敌人暂时排除，全都够不着时才继续尝试。
        var reachable = candidates.Where(creep => !IsExcluded(creep)).ToList();
        if (reachable.Count == 0)
        {
            reachable = candidates;
        }

        var best = reachable.OrderBy(creep => creep.IsBoss() ? 0 : 1).ThenBy(DistanceTo).First();

        // 距离相近时不换目标，避免在两个敌人之间来回跑。
        var shouldKeep = isCurrentValid
            && reachable.Contains(current)
            && current.IsBoss() == best.IsBoss()
            && DistanceTo(current) - DistanceTo(best) < SwitchAdvantage;
        return shouldKeep ? current : current = best;

        float DistanceTo(Creep creep) => Vector3.Distance(position, creep.transform.position);
    }

    public void Exclude(Creep creep)
    {
        excludedUntil[creep] = Time.unscaledTime + ExcludeDuration;
        nextScan = 0f;
    }

    // “不算怪”是靶子、蜘蛛网之类的东西，打不打都不影响清场。
    private static bool IsSelectable(Creep creep)
    {
        return creep && creep.能被选中 && !creep.data.HasKeyword("不算怪");
    }

    private bool IsExcluded(Creep creep)
    {
        return excludedUntil.TryGetValue(creep, out var until) && Time.unscaledTime < until;
    }
}
