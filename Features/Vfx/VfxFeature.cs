using System;
using System.Collections.Generic;
using System.Linq;
using Rogue;
using UnityEngine;
using CinderiaPlugin.Core;
using CinderiaPlugin.Core.Logging;
using CinderiaPlugin.Features.Spawning;

namespace CinderiaPlugin.Features.Vfx;

internal sealed class VfxFeature : CatalogFeature<string>
{
    private const float MouseDelay = 3f;

    private static readonly string[] CommonEffects =
    {
        "获得金币", "获得书页", "获得蜡烛", "获得石块", "获得魂", "获得碎片",
        "爆书页", "爆石块", "爆蜡烛", "爆魂",
        "血瓶治疗", "食物治疗", "Boss血球回血",
        "角色被攻击", "霸体受击", "霸体聚气",
        "猫之灵敏", "获得侵蚀", "解诅咒", "加攻", "加攻速", "Buff_锁链",
        "回家特效", "回家传送门",
        "获取魔卡特效", "侵蚀背景",
        "指路粒子"
    };

    private string pendingEffect;
    private float pendingTime;

    public override string Name => "特效";

    // 距离在鼠标处生成还有几秒，没有等待中的特效时为 0。
    public int Countdown => pendingEffect == null ? 0 : Mathf.Max(Mathf.CeilToInt(pendingTime - Time.unscaledTime), 1);

    public bool IsCommon(string effectName) => Array.IndexOf(CommonEffects, effectName) >= 0;

    public override void Update()
    {
        if (pendingEffect == null || Time.unscaledTime < pendingTime) return;

        var effectName = pendingEffect;
        pendingEffect = null;
        if (MouseUtil.TryGetGroundPosition(out var position))
        {
            Spawn(effectName, position);
        }
        else
        {
            LogBus.Warn("特效: 请先进入游戏场景");
        }
    }

    public void SpawnAtCharacter(string effectName)
    {
        var player = GameAccess.Player;
        if (!player)
        {
            LogBus.Warn("特效: 玩家未加载");
            return;
        }

        Spawn(effectName, player.transform.position);
    }

    // 点按钮时鼠标停在菜单上，留出时间让玩家把鼠标移到目标位置。
    public void SpawnAtMouse(string effectName)
    {
        pendingEffect = effectName;
        pendingTime = Time.unscaledTime + MouseDelay;
        LogBus.Info($"{MouseDelay:F0} 秒后在鼠标处生成: {effectName}");
    }

    // 游戏依次在这三张表里查找特效。
    protected override IEnumerable<string> Query(ExcelData excel) => CommonEffects.Union(excel.重置特效路径.Keys
        .Concat(excel.特效路径.Keys)
        .Concat(excel.代码硬编码特效路径.Keys)
        .OrderBy(name => name, StringComparer.Ordinal));

    private static void Spawn(string effectName, Vector3 position)
    {
        if (Effect.GetFromPool(effectName, position))
        {
            LogBus.Info($"特效已生成: {effectName}");
        }
        else
        {
            LogBus.Warn($"特效不存在: {effectName}");
        }
    }
}
