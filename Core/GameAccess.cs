using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Rogue;
using Rogue.Units;
using BuffData = Rogue.Data.Buff;
using CardData = Rogue.Data.MagicCard;
using Sprite = UnityEngine.Sprite;

namespace CinderiaPlugin.Core;

internal static class GameAccess
{
    public static ExcelData Excel => Rogue.Game.Excel;

    public static Sprite GetCardIcon(CardData card)
    {
        // 标题界面和进入关卡时游戏会异步预载图标，过早读取 Game.Icons 会触发同步加载。
        if (string.IsNullOrEmpty(card?.icon) || !RogueIconDataLoader.IsLoaded) return null;

        var icons = Rogue.Game.Icons;
        var table = card.kind == "道具" ? icons.道具图标 : icons.魔卡图标;
        return table != null && table.TryGetValue(card.icon, out var sprite) ? sprite : null;
    }

    public static Sprite GetBuffIcon(BuffData buff)
    {
        if (string.IsNullOrEmpty(buff?.buffIcon) || !RogueIconDataLoader.IsLoaded) return null;

        var table = Rogue.Game.Icons.Buff图标;
        return table != null && table.TryGetValue(buff.buffIcon, out var sprite) ? sprite : null;
    }

    // 场景切换时 Character.Inst 可能已销毁或尚未初始化，两种情况都视为玩家未加载。
    public static Character Player
    {
        get
        {
            var character = Character.Inst;
            return character && character.data != null && character.GetAttributes() != null ? character : null;
        }
    }

    // “继续游戏”进入场景后，角色数据还要过一会儿才恢复完。游戏没有公开这个状态，只能反射读取。
    public static bool IsRestoringSave =>
        (bool)AccessTools.PropertyGetter(typeof(Character), "当前场景正在等待继续游戏读档").Invoke(null, null);

    public static List<Creep> GetEnemies()
    {
        return Creep.AllCreeps == null
            ? new List<Creep>()
            : Creep.AllCreeps.Where(creep => creep && creep.Alive() && Unit.判定为怪物方(creep)).ToList();
    }
}
