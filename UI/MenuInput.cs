using UnityEngine;
using CinderiaPlugin.Core;
using CinderiaPlugin.Features.Combat.AutoBattle;
using CinderiaPlugin.UI.Widgets;

namespace CinderiaPlugin.UI;

// 排在游戏脚本之前执行：先取走菜单的快捷键，再清掉旧版输入，游戏就收不到菜单正在使用的键盘和鼠标。
[DefaultExecutionOrder(-10000)]
internal sealed class MenuInput : MonoBehaviour
{
    private void Update()
    {
        var isTyping = TextFields.IsTyping;
        if (Input.GetKeyDown(KeyCode.BackQuote)) CheatMenu.Instance.Toggle();
        if (!isTyping && Input.GetKeyDown(CheatApp.Config.AutoBattleKey.Value))
        {
            CheatApp.Features.Get<AutoBattleFeature>().Toggle();
        }

        KeyboardGuard.SetTyping(isTyping);
        if (KeyboardGuard.IsActive || CheatMenu.IsPointerOverMenu) Input.ResetInputAxes();
    }
}
