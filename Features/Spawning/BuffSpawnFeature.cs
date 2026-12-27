using System;
using System.Collections.Generic;
using System.Linq;
using Rogue;
using Rogue.Buffs;
using Rogue.Units;
using UnityEngine;
using CinderiaPlugin.Core;
using CinderiaPlugin.Core.Logging;
using BuffData = Rogue.Data.Buff;
using BuffInstance = Rogue.Buffs.Buff;

namespace CinderiaPlugin.Features.Spawning;

internal sealed class BuffSpawnFeature : CatalogFeature<BuffData>
{
    // 时长的特殊取值，由游戏规定。
    public const float DefaultDuration = -1f;
    public const float Permanent = 0f;

    private const string ShieldId = "护盾";
    private const float ShieldDuration = 30f;
    private const int MaxShield = 9999;

    private static readonly List<BuffInstance> None = new List<BuffInstance>();

    // 由菜单新建的 Buff，即使是永久时长也可以移除。
    private readonly List<BuffInstance> applied = new List<BuffInstance>();

    // 上次看到的玩家身上的 Buff，用来判断有没有变化。
    private readonly List<BuffInstance> snapshot = new List<BuffInstance>();
    private int checkedFrame = -1;
    private HashSet<BuffInstance> equipment = new HashSet<BuffInstance>();
    private ILookup<string, BuffInstance> active = None.ToLookup(GetId);
    private IReadOnlyList<BuffData> activeItems = Array.Empty<BuffData>();

    public override string Name => "Buff";

    // 玩家身上的 Buff，能移除的排在前面。没有变化时返回同一个数组。
    public IReadOnlyList<BuffData> Active
    {
        get
        {
            RefreshActive();
            return activeItems;
        }
    }

    public string GetLabel(BuffData buff) => string.IsNullOrEmpty(buff.name) ? buff.id : buff.name;

    public string GetDetail(BuffData buff) => GetLabel(buff) == buff.id ? "" : buff.id;

    // 层数和剩余时间，玩家身上没有时为空。
    public string GetStatus(BuffData buff)
    {
        RefreshActive();
        if (!active.Contains(buff.id)) return "";

        // 同一帧里刚移除的 Buff 还留在记录中。
        var instances = active[buff.id].Where(instance => instance).ToList();
        if (instances.Count == 0) return "";

        var stacks = instances.Sum(instance => instance.层数);
        var remaining = instances.SelectMany(instance => instance.每层buff持续时间).DefaultIfEmpty().Max();
        var time = !float.IsInfinity(remaining) ? $"{Mathf.Ceil(Mathf.Max(remaining, 0f))} 秒"
            : instances.Any(applied.Contains) ? "永久" : "自带";
        return stacks > 1 ? $"×{stacks}  {time}" : time;
    }

    public bool CanRemove(BuffData buff)
    {
        RefreshActive();
        return active[buff.id].Any(IsTemporary);
    }

    public void Apply(string buffId, float duration, int stacks)
    {
        var player = GameAccess.Player;
        if (!player)
        {
            LogBus.Warn("Buff: 玩家未加载");
            return;
        }

        if (!TryAdd(player, buffId, duration, stacks))
        {
            LogBus.Warn($"Buff 未生效: {buffId}（不存在或被当前状态免疫）");
            return;
        }

        var time = duration switch
        {
            DefaultDuration => "默认时长",
            Permanent => "永久",
            _ => $"{duration:0.#} 秒"
        };
        LogBus.Info($"Buff 已施加: {buffId} ×{stacks}，{time}");
    }

    public void ApplyShield()
    {
        var player = GameAccess.Player;
        if (!player)
        {
            LogBus.Warn("Buff: 玩家未加载");
            return;
        }

        // 护盾的一层就是一点护盾值。
        var amount = Mathf.Clamp(Mathf.RoundToInt(player.HpMax), 1, MaxShield);
        if (TryAdd(player, ShieldId, ShieldDuration, amount))
        {
            LogBus.Info($"护盾 +{amount}，持续 {ShieldDuration:F0} 秒，当前共 {player.护盾值:F0}");
        }
        else
        {
            LogBus.Warn("护盾未生效");
        }
    }

    public void Remove(BuffData buff)
    {
        var removed = RemoveTemporary(instance => GetId(instance) == buff.id);
        if (removed > 0) LogBus.Info($"Buff 已移除: {buff.id}");
        else LogBus.Warn($"Buff 未移除: 玩家身上没有 {buff.id}，或者它是装备和角色自带的");
    }

    public void RemoveTemporary()
    {
        var removed = RemoveTemporary(_ => true);
        LogBus.Info(removed > 0 ? $"已移除 {removed} 个临时 Buff" : "没有可移除的临时 Buff");
    }

    // 大多数 Buff 是游戏内部使用的，既没有名字也没有说明，排到后面。
    protected override IEnumerable<BuffData> Query(ExcelData excel) => excel.buffs
        .OrderBy(buff => string.IsNullOrEmpty(buff.name) && string.IsNullOrEmpty(buff.description))
        .ThenBy(buff => buff.id);

    // 光环类的 Buff 由管理器代持，真正的编号在管理器里。
    private static string GetId(BuffInstance buff) => buff is 光环管理 aura ? aura.光环data.id : buff.data.id;

    private static bool IsTimed(BuffInstance buff)
    {
        return buff.每层buff持续时间.Count > 0 && buff.每层buff持续时间.All(time => !float.IsInfinity(time));
    }

    private static HashSet<BuffInstance> GetEquipmentBuffs()
    {
        var manager = MagicCard_Manager.Inst;
        return manager
            ? new HashSet<BuffInstance>(manager.已拾取魔卡
                .Where(card => card)
                .SelectMany(card => card.buffs)
                .Select(entry => entry.buff)
                .Where(buff => buff))
            : new HashSet<BuffInstance>();
    }

    // 装备和角色自带的效果也是 Buff，删掉后不会恢复，还可能导致存档出错，因此只有有时限的和菜单添加的才算临时。
    // 附带在别的效果上的随来源一起消失，不单独处理。
    private bool IsTemporary(BuffInstance buff) =>
        buff && !buff.parent && !equipment.Contains(buff) && (applied.Contains(buff) || IsTimed(buff));

    // 每帧最多检查一次，有变化时才重新整理。
    private void RefreshActive()
    {
        if (checkedFrame == Time.frameCount) return;
        checkedFrame = Time.frameCount;

        var player = GameAccess.Player;
        var buffs = player ? player.GetBuffs().buffs : None;
        if (snapshot.SequenceEqual(buffs)) return;

        snapshot.Clear();
        snapshot.AddRange(buffs);
        equipment = GetEquipmentBuffs();
        active = snapshot.Where(buff => buff).ToLookup(GetId);
        activeItems = active
            .OrderByDescending(group => group.Any(IsTemporary))
            .Select(group => GameAccess.Excel.GetBuff(group.Key) ?? group.First().data)
            .ToArray();
    }

    // 返回移除的数量。
    private int RemoveTemporary(Func<BuffInstance, bool> matches)
    {
        var player = GameAccess.Player;
        if (!player) return 0;

        // 卡牌的效果可能刚叠加到已有的 Buff 上，要重新查一遍。
        equipment = GetEquipmentBuffs();
        var manager = player.GetBuffs();
        var removed = 0;
        foreach (var buff in manager.buffs.Where(buff => IsTemporary(buff) && matches(buff)).ToList())
        {
            // 删除一个 Buff 可能连带删除其他 Buff。
            if (!manager.buffs.Contains(buff)) continue;

            manager.DeleteBuff(buff);
            removed++;
        }

        return removed;
    }

    private bool TryAdd(Character player, string buffId, float duration, int stacks)
    {
        var manager = player.GetBuffs();
        var existing = new HashSet<BuffInstance>(manager.buffs);
        var buff = manager.AddBuff(buffId, duration, stacks);
        if (!buff)
        {
            return false;
        }

        // 叠加到已有 Buff 上时返回的是原来的实例，它不属于菜单。
        if (!existing.Contains(buff))
        {
            applied.RemoveAll(item => !item);
            applied.Add(buff);
        }

        return true;
    }
}
