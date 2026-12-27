using System;
using System.IO;
using Cysharp.Threading.Tasks;
using Rogue;
using Rogue.Items;
using UnityEngine;
using UnityEngine.SceneManagement;
using CinderiaPlugin.Core;
using CinderiaPlugin.Core.Logging;
using CinderiaPlugin.Features.World;
using GameUI = global::UI;

namespace CinderiaPlugin.Features.Progression;

internal sealed class SaveFeature : IFeature
{
    private const float ReturnToTitleTimeout = 20f;
    private const float TitleReadyTimeout = 30f;

    // 在老家返回标题时游戏会先存档，读取期间必须跳过，否则磁盘上的旧进度会被覆盖。
    public static bool IsSavingBlocked { get; private set; }

    public string Name => "存档";

    public bool IsBusy { get; private set; }

    public void Update()
    {
    }

    public void Save()
    {
        var problem = FindCommonProblem() ?? FindSaveProblem();
        if (problem != null)
        {
            LogBus.Warn($"无法保存: {problem}");
            return;
        }

        SaveAsync().Forget();
    }

    public void Load()
    {
        var problem = FindCommonProblem() ?? FindLoadProblem();
        if (problem != null)
        {
            LogBus.Warn($"无法读取: {problem}");
            return;
        }

        LoadAsync(SaveSystem.GlobalData.当前存档栏位).Forget();
    }

    private string FindCommonProblem()
    {
        var player = GameAccess.Player;
        if (!player || !Rogue.Game.Inst)
        {
            return "请先进入游戏场景";
        }

        if (IsBusy)
        {
            return "正在处理上一次操作";
        }

        if (!player.Alive())
        {
            return "角色已死亡";
        }

        if (Rogue.Game.进入下一关中 || CheatApp.Features.Get<TeleportFeature>().IsTeleporting || GameAccess.IsRestoringSave)
        {
            return "正在切换场景";
        }

        return SaveSystem.GlobalData.当前存档栏位 < 0 ? "没有选择存档栏位" : null;
    }

    // 这些场景里的临时数据写进存档后，读档会回到错误的地点。
    private static string FindSaveProblem()
    {
        if (Rogue.Game.PlayerData.回忆旅程 != null || 回忆重看.进行中)
        {
            return "回忆中不能存档";
        }

        return Rogue.Game.局外 && !SceneManager.GetActiveScene().name.Contains("老家") ? "小游戏中不能存档" : null;
    }

    private static string FindLoadProblem()
    {
        if (WavesManager.Inst && WavesManager.Inst.过场中)
        {
            return "请等过场动画结束";
        }

        if (!InputManager.处于战斗界面 && !Rogue.Game.Inst.globalTimeScale.isPaused)
        {
            return "请先关闭当前的对话或选择界面";
        }

        return File.Exists(SaveSystem.SaveFilePath_GlobalData) ? null : "没有找到存档文件";
    }

    private async UniTaskVoid SaveAsync()
    {
        IsBusy = true;
        var previousTime = SaveSystem.上次保存时间;
        try
        {
            // 写入失败时游戏只记日志、不抛异常，只能靠保存时间有没有更新来判断。
            SaveSystem.上次保存时间 = -1f;
            await Rogue.Game.保存数据("修改菜单");
            if (SaveSystem.上次保存时间 >= 0f)
            {
                LogBus.Info(Rogue.Game.局内 ? "存档已保存，读档后会回到当前房间" : "存档已保存");
            }
            else
            {
                LogBus.Error("存档写入失败，原因见游戏日志");
            }
        }
        catch (Exception ex)
        {
            LogBus.Error($"保存存档时出错: {ex}");
        }
        finally
        {
            if (SaveSystem.上次保存时间 < 0f)
            {
                SaveSystem.上次保存时间 = previousTime;
            }

            IsBusy = false;
        }
    }

    // 直接替换内存里的存档不会还原角色和场景，因此走游戏自己的流程：返回标题，再进入同一个存档。
    private async UniTaskVoid LoadAsync(int slot)
    {
        IsBusy = true;
        try
        {
            LogBus.Info("正在读取存档，请稍候");
            if (!await ReturnToTitle())
            {
                LogBus.Error("读取失败: 没有回到标题界面");
                return;
            }

            if (!await WaitFor(IsTitleReady, TitleReadyTimeout))
            {
                LogBus.Error("读取失败: 标题界面没有响应，请手动选择存档");
                return;
            }

            // 栏位为空时点击会新开一局，不能继续。
            var data = SaveSystem.GlobalData.存档栏位[slot];
            if (data == null || string.IsNullOrEmpty(data.地点))
            {
                LogBus.Error($"读取失败: 存档栏位 {slot + 1} 是空的");
                return;
            }

            var title = GameUI.UI_开始游戏界面.Inst;
            title.m_开始游戏.onClick.Call();
            ((GameUI.UI_存档栏)title.m_选择存档弹窗.m_存档栏位.GetChildAt(slot)).m_存档位.onClick.Call();
            LogBus.Info($"已读取存档栏位 {slot + 1}");
        }
        catch (Exception ex)
        {
            LogBus.Error($"读取存档时出错: {ex}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private static async UniTask<bool> ReturnToTitle()
    {
        IsSavingBlocked = true;
        try
        {
            Rogue.Game.Inst.globalTimeScale.PauseGame();
            var pauseMenu = GameUI.UI_暂停界面.Inst;
            pauseMenu.进入界面();
            pauseMenu.m_返回标题.onClick.Call();
            pauseMenu.m_退出游戏确认弹窗.m_确认按钮.onClick.Call();
            return await WaitFor(() => Game_主菜单.在主菜单, ReturnToTitleTimeout);
        }
        finally
        {
            IsSavingBlocked = false;
        }
    }

    // 标题动画播完之前按钮不可点，提前触发会打乱界面状态。
    private static bool IsTitleReady()
    {
        var title = GameUI.UI_开始游戏界面.Inst;
        return Game_主菜单.在主菜单
            && Game_主菜单.taptap校验通过
            && !GameUI.UI_主界面.禁止选中焦点
            && Tool.FairyGObjectAlive(title)
            && title.m_开始游戏.touchable;
    }

    private static async UniTask<bool> WaitFor(Func<bool> condition, float timeout)
    {
        var deadline = Time.realtimeSinceStartup + timeout;
        while (!condition())
        {
            if (Time.realtimeSinceStartup > deadline)
            {
                return false;
            }

            await UniTask.Yield();
        }

        return true;
    }
}
