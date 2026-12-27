using Rogue.Global;
using Rogue.Units;
using UnityEngine;
using CinderiaPlugin.Core;
using CinderiaPlugin.Core.Logging;

namespace CinderiaPlugin.Features.Player;

internal sealed class PlayerFeature : IFeature
{
    public string Name => "玩家";

    // 小绿的魔力是召唤条，满了就自动召唤。
    public bool IsSummoner => GameAccess.Player is 小绿;

    // 游戏每帧用该系数重新计算 Time.timeScale，直接写 timeScale 会破坏暂停和慢动作。
    public float TimeScale
    {
        get => GlobalTimeScale.debug全局时间系数;
        set => GlobalTimeScale.debug全局时间系数 = value;
    }

    public void Update()
    {
        if (!CheatApp.Config.InfiniteMana.Value)
        {
            return;
        }

        // 小绿超出上限的部分也要收回，否则关闭后会连续召唤。
        var player = GameAccess.Player;
        if (player && !Mathf.Approximately(player.Mp, player.MpMax))
        {
            player.Mp = player.MpMax;
        }
    }

    public void FullHeal()
    {
        var player = GameAccess.Player;
        if (!player)
        {
            LogBus.Warn("玩家未加载");
            return;
        }

        player.Networkhp服务器说是这个数 = player.HpMax;
        player.Mp = Mathf.Max(player.Mp, player.MpMax);
        LogBus.Info($"已满血满蓝: HP {player.hp服务器说是这个数:F0}/{player.HpMax:F0}，MP {player.Mp:F0}/{player.MpMax}");
    }
}
