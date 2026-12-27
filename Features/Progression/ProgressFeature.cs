using System.Linq;
using Cysharp.Threading.Tasks;
using Rogue;
using UnityEngine;
using CinderiaPlugin.Core;
using CinderiaPlugin.Core.Logging;
using GameUI = global::UI;

namespace CinderiaPlugin.Features.Progression;

internal sealed class ProgressFeature : IFeature
{
    // 游戏把剩余次数显示成 Buff 的层数，再多就会卡顿。
    public const int MaxCount = 999;

    // 实际的显示和隐藏由 DeveloperMenuPatch 完成。
    public static bool IsDeveloperMenuOpen { get; private set; }

    public string Name => "进度";

    public int Revives
    {
        get
        {
            var player = GameAccess.Player;
            return player ? player.复活次数 : 0;
        }
        set
        {
            var player = GameAccess.Player;
            if (!player)
            {
                LogBus.Warn("复活次数: 玩家未加载");
                return;
            }

            player.复活次数 = Mathf.Clamp(value, 0, MaxCount);
            LogBus.Info($"复活次数: {player.复活次数}");
        }
    }

    // 选卡界面打开时使用的是自己的副本，重新打开后才会读到新的次数。
    public int Rerolls
    {
        get => CurrentSave?.三选一刷新次数 ?? 0;
        set
        {
            var save = CurrentSave;
            if (save == null)
            {
                LogBus.Warn("刷新次数: 玩家未加载");
                return;
            }

            save.三选一刷新次数 = Mathf.Clamp(value, 0, MaxCount);
            LogBus.Info($"刷新次数: {save.三选一刷新次数}");
        }
    }

    // 玩家加载之后才确定用的是哪个存档。
    private static PlayerData CurrentSave => GameAccess.Player ? Rogue.Game.PlayerData : null;

    public void Update()
    {
    }

    public void ToggleDeveloperMenu()
    {
        if (!Tool.FairyGObjectAlive(GameUI.UI_主界面.Inst))
        {
            LogBus.Warn("请先进入游戏场景");
            return;
        }

        IsDeveloperMenuOpen = !IsDeveloperMenuOpen;
        LogBus.Info(IsDeveloperMenuOpen ? "开发者菜单已打开，请用鼠标点击其中的按钮，列出的快捷键不会生效" : "开发者菜单已关闭");
    }

    public bool IsUnlocked(string character) => CurrentSave?.历史.Contains(GetUnlockFlag(character)) == true;

    public void Unlock(string character)
    {
        var save = CurrentSave;
        if (save == null)
        {
            LogBus.Warn("解锁失败: 玩家未加载");
            return;
        }

        LogBus.Info(save.历史.Add(GetUnlockFlag(character)) ? $"已解锁: {character}" : $"之前已解锁: {character}");
    }

    // 直接写入当前存档，无法撤销。
    public void UnlockEverything()
    {
        var game = Rogue.Game.Inst;
        if (!game || !GameAccess.Player)
        {
            LogBus.Warn("请先进入游戏场景");
            return;
        }

        foreach (var stages in game.excel.状态.GroupBy(state => state.id.RemoveLastNum()).ToList())
        {
            game.重新设置状态(stages.Key, stages.Max(state => state.id.GetLastNum()));
        }

        GameUI.UI_道具图鉴界面.全开道具相关内容();
        GameUI.UI_热度界面.解锁完热度上限();
        if (Rogue.Game.局外)
        {
            game.根据状态刷新场景();
        }

        SaveSystem.Save(SaveGlobalData: true, SaveSettings: false).Forget();
        LogBus.Info("全解锁完成，正在写入存档");
    }

    private static string GetUnlockFlag(string character) => $"在家跟{character}聊过了";
}
