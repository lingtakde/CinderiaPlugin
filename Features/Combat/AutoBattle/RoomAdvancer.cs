using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using Rogue;
using Rogue.Data;
using Rogue.Items;
using Rogue.Units;
using UnityEngine;
using CinderiaPlugin.Core;
using CinderiaPlugin.Core.Logging;

namespace CinderiaPlugin.Features.Combat.AutoBattle;

// 清场后领取奖励、捡起道具，再走向出口。游戏要求先拿奖励才会开门，三选一之类的选择留给玩家。
internal sealed class RoomAdvancer
{
    private const float SettleDelay = 1.5f;
    private const float InteractDelay = 0.25f;
    private const float InteractInterval = 0.5f;
    private const int MaxInteractions = 4;

    // 玩家自己丢下的道具，以及交互多次都没有反应的东西。
    private readonly HashSet<可拾取物> ignored = new HashSet<可拾取物>();
    private readonly HashSet<道具> knownLoot = new HashSet<道具>();

    private WavesManager room;
    private Boss吸血鬼演出 portalOwner;
    private 房间_出口 exit;
    private int carriedCount;
    private float settledSince;

    private 可拾取物 interacting;
    private int interactions;
    private float selectedSince;
    private float nextInteraction;

    public string Status { get; private set; }

    private static bool IsBackpackFull => MagicCard_Manager.Inst.道具列表.All(card => card);

    // 战斗、过场或查看界面之后重新计时，等新掉落的东西落地。
    public void Hold() => settledSince = Time.time;

    // 返回接下来要走到的位置，null 表示留在原地。
    public Vector3? FindGoal(Character player)
    {
        var waves = WavesManager.Inst;
        if (room != waves)
        {
            EnterRoom(waves);
        }

        if (waves.战斗中)
        {
            Hold();
            return Stay("等待下一波敌人");
        }

        // 商店和事件房要不要离开由玩家决定。
        if (!waves.战斗过 || !IsCombatRoom(Rogue.Game.当前关卡数据?.Map))
        {
            return Stay("这里不是战斗房间，请自行前往下一关");
        }

        TrackDroppedLoot();

        var position = player.transform.position;
        var item = FindCollectible(waves, position);
        if (item)
        {
            Hold();
            return Collect(player, item);
        }

        var isPortalOpen = portalOwner && portalOwner.等待传送中 && portalOwner.传送门;
        if (!waves.isRewardPicked && !isPortalOpen)
        {
            Hold();
            return Stay("等待领取奖励");
        }

        if (Time.time - settledSince < SettleDelay)
        {
            return Stay("准备前往下一关");
        }

        if (isPortalOpen)
        {
            return Go("正在前往传送门", portalOwner.传送门.transform.position);
        }

        FindExit(position);
        if (!exit)
        {
            return Stay("等待开门，房间里可能还有事件要处理");
        }

        // 碰撞体的中心悬在空中，按地面高度才能找到旁边的路。
        var doorway = exit.进门碰撞体.bounds.center;
        doorway.y = position.y;
        return Go("正在前往下一关", doorway);
    }

    private void EnterRoom(WavesManager waves)
    {
        room = waves;
        exit = null;
        interacting = null;
        carriedCount = 0;
        ignored.Clear();
        knownLoot.Clear();
        Hold();

        // 吸血鬼的房间没有出口，要走进 Boss 死后出现的传送门。
        portalOwner = Object.FindFirstObjectByType<Boss吸血鬼演出>();
    }

    // 在商店里继续游戏也会被标记为“战斗过”，所以还要看房间类型。
    private static bool IsCombatRoom(Rogue.Data.Map map)
    {
        return map != null
            && (map.mapType == MapType.Boss
                || map.mapType == MapType.普通战斗 && map.enemyGroup != null && map.enemyGroup.Length > 0);
    }

    // 背包里的道具变少，同时地上多出道具，说明是玩家丢下的，不能再捡回来。
    private void TrackDroppedLoot()
    {
        var count = MagicCard_Manager.Inst.道具列表.Count(card => card);
        var loot = 可拾取物.所有可拾取物.OfType<道具>().Where(item => item).ToList();
        if (count < carriedCount)
        {
            ignored.UnionWith(loot.Where(item => !knownLoot.Contains(item)));
        }

        carriedCount = count;
        knownLoot.UnionWith(loot);
    }

    private 可拾取物 FindCollectible(WavesManager waves, Vector3 position)
    {
        return 可拾取物.所有可拾取物
            .Where(item => item && item.isActiveAndEnabled && !item.IsDestroy && !ignored.Contains(item) && IsWanted(item))
            .OrderBy(item => item.IsRoomReward() ? 0 : 1)
            .ThenBy(item => Vector3.Distance(position, item.transform.position))
            .FirstOrDefault();

        // 额外资源也会触发“已拿奖励”，要等本关奖励拿完再碰，否则存档会以为奖励已经领过。
        bool IsWanted(可拾取物 item)
        {
            return item.IsRoomReward()
                || waves.isRewardPicked && item is 道具 or 书 or 烛台 or 魔女石像 or 魂箱;
        }
    }

    private Vector3? Collect(Character player, 可拾取物 item)
    {
        if (!ReferenceEquals(Select.Selected, item))
        {
            selectedSince = Time.unscaledTime;
            return Go(item is 道具 ? "正在去捡道具" : "正在去领取奖励", item.transform.position);
        }

        // 直接离开的话，地上的道具会被分解，所以停下来让玩家取舍。
        if (item is 道具 && IsBackpackFull)
        {
            return Stay("背包已满，请处理地上的道具");
        }

        if (!player.castingSkill
            && Time.unscaledTime - selectedSince >= InteractDelay
            && Time.unscaledTime >= nextInteraction)
        {
            Interact(item);
        }

        return Stay(item is 道具 ? "正在捡道具" : "正在领取奖励");
    }

    private void Interact(可拾取物 item)
    {
        nextInteraction = Time.unscaledTime + InteractInterval;
        if (interacting != item)
        {
            interacting = item;
            interactions = 0;
        }

        // 例如没有东西可升级时的魔镜，交互后什么都不会发生。
        if (++interactions > MaxInteractions)
        {
            ignored.Add(item);
            LogBus.Warn($"自动战斗: {item.name} 交互后没有反应，已跳过");
            return;
        }

        Rogue.Game.Inst.input.模拟交互短按().Forget();
    }

    // 选定出口后不再更换，避免在两个出口之间来回走。玩家手动走动后，改去离玩家最近的出口。
    private void FindExit(Vector3 position)
    {
        if (IsUsable(exit) && InputManager.当前移动输入方向() == Vector3.zero)
        {
            return;
        }

        var previous = exit;
        exit = Rogue.Game.Inst.GetMap().exits
            .Where(IsUsable)
            .OrderBy(candidate => Vector3.Distance(position, candidate.进门碰撞体.bounds.center))
            .FirstOrDefault();
        if (exit && exit != previous)
        {
            LogBus.Info($"自动战斗: 前往出口 {exit.Name}");
        }
    }

    // “回家”的出口会结束这一局，不自动进入。
    private static bool IsUsable(房间_出口 candidate)
    {
        return candidate
            && candidate.isActiveAndEnabled
            && !candidate.回家
            && candidate.进门碰撞体
            && candidate.进门碰撞体.enabled;
    }

    private Vector3? Stay(string status)
    {
        Status = status;
        return null;
    }

    private Vector3? Go(string status, Vector3 destination)
    {
        Status = status;
        return destination;
    }
}
