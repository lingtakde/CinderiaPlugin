using System;
using System.Collections.Generic;
using System.Linq;
using Rogue;
using Rogue.Skills;
using Rogue.Units;
using UnityEngine;
using CinderiaPlugin.Core;
using CinderiaPlugin.Core.Logging;
using CinderiaPlugin.Features.Spawning;

namespace CinderiaPlugin.Features.Player;

// 玩家的属性，游戏按“（基础值 + 所有增加值）× 所有倍率”计算。
internal sealed class AttributeFeature : CatalogFeature<string>
{
    // 再大的数值在游戏里换算成整数时会溢出。
    private const float MaxValue = 1e9f;
    private const float MaxCount = 100f;

    // 这些属性不在游戏的属性表里，但代码会读取，修改后同样生效，默认值都是 0。
    private static readonly string[] UnlistedAttributes =
    {
        "吸血", "索敌范围", "动画速度", "蓄力速度", "施法特效大小", "被暴击伤害",
        "技能冷却固定值", "技能间隔", "子弹持续时间", "子弹作用间隔", "冲刺时间", "冲刺冷却速率",
        "血瓶治疗量", "商店血瓶治疗量", "加复活回血百分比", "加商店免费刷新次数", "加商店基础价格", "道具分解给碎片"
    };

    // 这些属性是多少，游戏就创建多少个图标或子弹，太多会卡死。
    private static readonly string[] Counts = { "增加冲刺次数", "弹夹容量", "散弹数", "额外连击数" };

    private readonly Dictionary<string, AttributeChange> changes = new Dictionary<string, AttributeChange>();

    private UnitAttributesManager changedAttributes;

    public override string Name => "属性";

    public float Get(string attributeName)
    {
        var player = GameAccess.Player;
        return player ? player.GetAttributes().Get(attributeName) : 0f;
    }

    public float GetDefault(string attributeName) =>
        GameAccess.Excel.可用属性.TryGetValue(attributeName, out var value) ? value : 0f;

    public bool IsModified(string attributeName)
    {
        var player = GameAccess.Player;
        return player && player.GetAttributes() == changedAttributes
            && changes.TryGetValue(attributeName, out var change) && change.IsModified;
    }

    // 用增加值而不是倍率来达到目标，以后捡到的加成就不会跟着放大。
    public void Set(string attributeName, float target)
    {
        var limit = GetLimit(attributeName);
        if (target > limit) LogBus.Warn($"{attributeName} 最多改到 {limit:0}");
        target = Mathf.Clamp(target, -MaxValue, limit);
        Modify(attributeName, change =>
        {
            if (!change.TryReach(target)) LogBus.Warn($"{attributeName} 被其他效果固定住，暂时改不到 {target:0.##}");
        });
    }

    public void Add(string attributeName, float amount)
    {
        var target = Get(attributeName) + amount;
        if (target > GetLimit(attributeName)) Set(attributeName, target);
        else Modify(attributeName, change => change.Add(amount));
    }

    public void Multiply(string attributeName, float factor)
    {
        var value = Get(attributeName);
        if (Mathf.Approximately(value, 0f)) LogBus.Warn($"{attributeName} 当前为 0，倍率不会生效，请直接输入数值");
        else if (value * factor > GetLimit(attributeName)) Set(attributeName, value * factor);
        else Modify(attributeName, change => change.Multiply(factor));
    }

    public void Reset(string attributeName) => Modify(attributeName, change => change.Restore(0f, 1f));

    protected override IEnumerable<string> Query(ExcelData excel) => excel.可用属性.Keys.Union(UnlistedAttributes);

    private static float GetLimit(string attributeName) => Array.IndexOf(Counts, attributeName) >= 0 ? MaxCount : MaxValue;

    private void Modify(string attributeName, Action<AttributeChange> modify)
    {
        var player = GameAccess.Player;
        if (!player)
        {
            LogBus.Warn("属性: 玩家未加载");
            return;
        }

        // 游戏会把角色强制转换成小蓝，换成别的角色会抛异常。
        if (attributeName.Contains("小蓝霜寒值上限") && player is not 小蓝)
        {
            LogBus.Warn($"{attributeName} 只有小蓝能修改");
            return;
        }

        // 换角色或重新开局后属性对象会重建，之前的修改随之失效。
        var attributes = player.GetAttributes();
        if (attributes != changedAttributes)
        {
            changes.Clear();
            changedAttributes = attributes;
        }

        if (!changes.TryGetValue(attributeName, out var change))
        {
            change = new AttributeChange(attributes, attributeName);
            changes[attributeName] = change;
        }

        var before = change.Value;
        if (attributeName.Contains("体力上限")) ModifyHealth(player, change, modify);
        else if (attributeName.Contains("魔力上限")) ModifyMana(player, change, modify);
        else modify(change);
        LogBus.Info($"{attributeName}: {before:0.##} → {change.Value:0.##}");
    }

    // 上限变化时游戏会按比例换算当前生命。上限归零会得到无效的数值，调整途中变成负数会让生命只剩 1 点，因此自己恢复比例。
    private static void ModifyHealth(Character player, AttributeChange change, Action<AttributeChange> modify)
    {
        var (added, multiplied) = (change.Added, change.Multiplied);
        var ratio = player.hp服务器说是这个数 / player.HpMax;
        modify(change);
        if (player.HpMax < 1f)
        {
            change.Restore(added, multiplied);
            LogBus.Warn("生命上限至少要有 1 点");
        }

        player.Networkhp服务器说是这个数 = ratio * player.HpMax;
    }

    // 上限降低时魔力跟着减少，这不算消耗，否则“每消耗若干魔力触发”的效果会接连触发，数值大时会卡死游戏。
    private static void ModifyMana(Character player, AttributeChange change, Action<AttributeChange> modify)
    {
        var events = player.GetEvents();
        var listeners = events.角色蓝量改变时Event;
        events.角色蓝量改变时Event = null;
        try
        {
            var (added, multiplied) = (change.Added, change.Multiplied);
            var ratio = player.MpMax > 0 ? player.Mp / player.MpMax : 1f;
            modify(change);
            if (player.MpMax < 1)
            {
                change.Restore(added, multiplied);
                LogBus.Warn("魔力上限要在 1 到 21 亿之间");
            }

            player.Mp = ratio * player.MpMax;
        }
        finally
        {
            events.角色蓝量改变时Event = listeners;
        }
    }

    // 菜单对一项属性的全部改动，可以精确撤销。
    private sealed class AttributeChange
    {
        private const int MaxSteps = 8;

        // 游戏把关键字和来源都相同的加成合并成一项。换用自己的关键字，数值再大也不会吃掉游戏加成的精度。
        // 不以特殊符号开头的关键字没有任何限制条件，效果和没有关键字一样。
        private static readonly ParsedKeywords Marker = ParsedKeywordsCache.Get(new[] { "修改菜单" });

        private readonly UnitAttributesManager attributes;
        private readonly string name;

        public AttributeChange(UnitAttributesManager attributes, string name)
        {
            this.attributes = attributes;
            this.name = name;
        }

        public float Added { get; private set; }

        public float Multiplied { get; private set; } = 1f;

        public float Value => attributes.Get(name);

        public bool IsModified => Added != 0f || Multiplied != 1f;

        public void Add(float amount)
        {
            attributes.修改值(name, amount, Marker);
            Added += amount;
        }

        public void Multiply(float factor)
        {
            attributes.修改值(name, factor, Marker, 加属性: false);
            Multiplied *= factor;
        }

        // 身上已有的倍率会放大增加的部分。先在副本上量出实际倍率，再一次加到位，途中不会触发别的效果。
        // 要往上试：移速有下限，往下试会碰到它，量出的倍率不准。数值怎么加都不变时返回 false。
        public bool TryReach(float target)
        {
            var copy = attributes.Clone();
            var start = Value;
            var value = start;
            var step = Mathf.Max(1f, Mathf.Abs(target - start));
            var amount = 0f;
            for (var i = 0; i < MaxSteps && value <= start; i++, step *= 2f)
            {
                copy.修改值(name, step, Marker);
                amount += step;
                value = copy.Get(name);
            }

            copy.修改值(name, step, Marker);
            var scale = (copy.Get(name) - value) / step;
            if (scale <= 0f) return false;

            Add(amount + (target - value) / scale);
            // 补上浮点误差。
            Add((target - Value) / scale);
            return true;
        }

        public void Restore(float added, float multiplied)
        {
            Add(added - Added);
            // 从很大的数减回来会有误差，再补一次就能完全还原。
            Add(added - Added);
            Multiply(multiplied / Multiplied);
            Multiplied = multiplied;
        }
    }
}
