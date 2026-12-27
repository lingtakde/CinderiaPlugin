using System.Collections.Generic;
using System.Linq;
using Rogue;
using Rogue.Units;
using UnityEngine;
using CinderiaPlugin.Core;
using CinderiaPlugin.Core.Logging;
using EnemyData = Rogue.Data.Unit;

namespace CinderiaPlugin.Features.Spawning;

internal sealed class EnemySpawnFeature : CatalogFeature<EnemyData>
{
    private const string EnemyLabel = "敌人";
    private const float SpawnDistance = 6f;

    public override string Name => "敌人";

    public string GetLabel(EnemyData unit) => unit.GetDisplayName();

    public string GetDetail(EnemyData unit)
    {
        return unit.GetDisplayName() == unit.id ? $"HP {unit.hp}" : $"{unit.id} · HP {unit.hp}";
    }

    public bool IsBoss(EnemyData unit) => unit.HasLabel("BOSS");

    // 操作列表时鼠标必然停在菜单上，鼠标位置没有意义，因此生成在玩家身边。
    public void SpawnNearPlayer(EnemyData unit, int count)
    {
        var player = GameAccess.Player;
        if (!player)
        {
            LogBus.Warn("敌人: 请先进入游戏场景");
            return;
        }

        if (RogueAssetCache.GetUnit(unit.id) is not Creep)
        {
            LogBus.Warn($"敌人未生成: {unit.id} 没有预制体，或不是怪物");
            return;
        }

        var spawned = 0;
        for (var i = 0; i < count; i++)
        {
            var direction = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
            var position = MapUtils.ClampToNavMesh(player.transform.position + direction * SpawnDistance, 包括陷阱: false);
            if (WavesManager.SpawnUnit(unit.id, position, Quaternion.LookRotation(Vector3.back))) spawned++;
        }

        if (spawned > 0)
        {
            LogBus.Info(spawned == 1 ? $"敌人已生成: {unit.id}" : $"敌人已生成: {unit.id} ×{spawned}");
        }
        else
        {
            LogBus.Warn($"敌人未生成: {unit.id}");
        }
    }

    // 单位表里还有主角、宠物、召唤物和机关。
    protected override IEnumerable<EnemyData> Query(ExcelData excel)
    {
        return excel.units
            .Where(unit => unit.HasLabel(EnemyLabel) || unit.prefab == EnemyLabel)
            .OrderBy(unit => unit.id);
    }
}
