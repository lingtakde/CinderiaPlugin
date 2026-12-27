using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using Rogue;
using Rogue.Data;
using Rogue.Items;
using Rogue.NPCs;
using UnityEngine;
using UnityEngine.SceneManagement;
using CinderiaPlugin.Core;
using CinderiaPlugin.Core.Logging;
using CinderiaPlugin.Features.Progression;
using CinderiaPlugin.Features.Spawning;
using Map = Rogue.Data.Map;

namespace CinderiaPlugin.Features.World;

internal sealed class TeleportFeature : CatalogFeature<Map>
{
    public static readonly string[] Rewards = { "宝箱", "能力", "魔卡", "圣水", "魔镜", "金币", "蛋糕", "药水", "无" };

    private const float SwitchTimeout = 30f;
    private const int LastChapter = 5;

    public override string Name => "传送";

    // 传送开始后约 1 秒才切换场景，这段时间游戏自己的“进入下一关中”还没有变化。
    public bool IsTeleporting { get; private set; }

    // 指定的奖励，按游戏随机时为空。
    public string Reward =>
        CheatApp.Config.RepeatReward.Value ? CheatApp.Config.FixedReward.Value : FateManager.下一关出的reward;

    // 多张地图会共用一个场景，优先按关卡数据里的编号判断。
    private static Map CurrentMap
    {
        get
        {
            var scene = SceneManager.GetActiveScene().name;
            var map = Rogue.Game.当前关卡数据?.Map;
            return map != null && map.scene == scene ? map : GameAccess.Excel.maps.FirstOrDefault(item => item.scene == scene);
        }
    }

    // 普通房间的编号只是序号，场景名更好认。
    public string GetLabel(Map map) => HasPlainNumber(map) ? map.scene.TrimStart('d', '★') : map.id;

    public string GetDetail(Map map)
    {
        var detail = $"{map.mapType} · {(HasPlainNumber(map) ? map.id : map.scene)}";
        return map.chapter is > 0 and <= LastChapter ? $"第 {map.chapter} 章 · {detail}" : detail;
    }

    public bool IsCurrent(Map map) => GameAccess.Player && map.id == CurrentMap?.id;

    // 再次选择同一个奖励表示取消。
    public void ToggleReward(string reward)
    {
        var config = CheatApp.Config;
        if (reward == Reward)
        {
            config.RepeatReward.Value = false;
            FateManager.下一关出的reward = null;
            LogBus.Info("奖励已恢复随机");
        }
        else if (config.RepeatReward.Value)
        {
            config.FixedReward.Value = reward;
            LogBus.Info($"每关奖励: {reward}");
        }
        else
        {
            FateManager.下一关出的reward = reward;
            LogBus.Info($"下一关奖励: {reward}");
        }
    }

    public void ToggleRepeatReward()
    {
        var config = CheatApp.Config;
        config.RepeatReward.Value = !config.RepeatReward.Value;
        if (!config.RepeatReward.Value)
        {
            LogBus.Info("奖励已恢复随机");
            return;
        }

        config.FixedReward.Value = FateManager.下一关出的reward ?? config.FixedReward.Value;
        FateManager.下一关出的reward = null;
        LogBus.Info($"每关奖励: {config.FixedReward.Value}");
    }

    // 进入新房间、读取奖励之前调用。只改有敌人的普通房；圣水房和回忆房有自己的流程，不能替换。
    // 有些地图放不下某种奖励，游戏把它们写在 ban 里。继续游戏和从特殊房间返回时，奖励可能已经领过了。
    public static void ApplyRepeatReward()
    {
        var config = CheatApp.Config;
        var reward = config.FixedReward.Value;
        var room = Rogue.Game.当前关卡数据;
        var map = room?.Map;
        if (!config.RepeatReward.Value || !Rewards.Contains(reward) || FateManager.下一关出的reward != null) return;
        if (Rogue.Game.局外 || map is not { mapType: MapType.普通战斗 } || map.enemyGroup.Length == 0) return;
        if (room.Reward is "圣水" or "回忆" || (map.ban ?? "").SplitKeywords().Contains(reward)) return;
        if (GameAccess.IsRestoringSave || 时空门流程.正在返回 || 回忆流程.正在返回) return;

        FateManager.下一关出的reward = reward;
    }

    public void TeleportTo(Map map) => Teleport(map, reward: null, clearCache: false);

    // 重新加载同一个场景时，对象池和资源缓存里还留着旧场景的对象，需要先清掉。
    public void RestartRoom() => Teleport(CurrentMap, Rogue.Game.当前关卡数据?.Reward, clearCache: true);

    public void TriggerRoomCleared()
    {
        var player = GameAccess.Player;
        if (!player)
        {
            LogBus.Warn("玩家未加载");
            return;
        }

        player.GetEvents().清场时Event?.Invoke();
        LogBus.Info("已触发清场");
    }

    protected override IEnumerable<Map> Query(ExcelData excel) => excel.maps.Where(map => !string.IsNullOrEmpty(map.id));

    private static bool HasPlainNumber(Map map) => char.IsDigit(map.id[0]);

    private void Teleport(Map target, string reward, bool clearCache)
    {
        var game = Rogue.Game.Inst;
        if (!GameAccess.Player || !game)
        {
            LogBus.Warn("传送失败: 玩家未加载");
            return;
        }

        if (IsTeleporting
            || Rogue.Game.进入下一关中
            || GameAccess.IsRestoringSave
            || CheatApp.Features.Get<SaveFeature>().IsBusy)
        {
            LogBus.Warn("传送失败: 正在切换场景");
            return;
        }

        // 切换场景的倒计时受暂停影响，暂停时传送会一直卡在黑屏。
        if (game.globalTimeScale.isPaused)
        {
            LogBus.Warn("传送失败: 请先关闭暂停界面");
            return;
        }

        if (target == null)
        {
            LogBus.Warn("传送失败: 地图表中没有当前场景");
            return;
        }

        if (!Application.CanStreamedLevelBeLoaded(target.scene))
        {
            LogBus.Warn($"传送失败: 当前版本的游戏没有包含场景 {target.scene}");
            return;
        }

        LogBus.Info($"正在前往: {GetLabel(target)}");
        TeleportAsync(target.id, reward, clearCache).Forget();
    }

    private async UniTaskVoid TeleportAsync(string mapId, string reward, bool clearCache)
    {
        IsTeleporting = true;
        try
        {
            NPC.强制中止对话();
            NPC.禁所有交互();
            if (clearCache)
            {
                Rogue.Game.ClearPoolAll();
                Rogue.Game.清空RogueAsset缓存();
            }

            // 该方法在新场景激活前就会返回，要等场景真正换掉才能允许下一次传送。
            var previousScene = SceneManager.GetActiveScene();
            await 传送器.传送到指定场景(mapId, reward);
            var deadline = Time.realtimeSinceStartup + SwitchTimeout;
            while (SceneManager.GetActiveScene() == previousScene && Time.realtimeSinceStartup < deadline)
            {
                await UniTask.Yield();
            }
        }
        catch (Exception ex)
        {
            LogBus.Error($"传送时出错: {ex}");
        }
        finally
        {
            IsTeleporting = false;
        }
    }
}
