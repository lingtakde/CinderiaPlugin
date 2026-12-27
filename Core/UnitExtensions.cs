using HarmonyLib;
using Rogue.Buffs;
using Rogue.Items;
using Rogue.Units;
using UnityEngine;

namespace CinderiaPlugin.Core;

internal static class UnitExtensions
{
    private const string PlaceholderName = "？？？";

    // 以下字段在游戏程序集中是 internal，无法直接引用，统一在此处以强类型方式访问。
    private static readonly AccessTools.FieldRef<Unit, UnitAttributesManager> AttributesRef =
        AccessTools.FieldRefAccess<Unit, UnitAttributesManager>("属性");

    private static readonly AccessTools.FieldRef<Unit, Buff_Manager> BuffsRef =
        AccessTools.FieldRefAccess<Unit, Buff_Manager>("buffs");

    private static readonly AccessTools.FieldRef<Unit, UnitEvent> EventsRef =
        AccessTools.FieldRefAccess<Unit, UnitEvent>("unitEvent");

    private static readonly AccessTools.FieldRef<Unit, bool> UndyingRef =
        AccessTools.FieldRefAccess<Unit, bool>("不死");

    private static readonly AccessTools.FieldRef<Unit, bool> BossRef =
        AccessTools.FieldRefAccess<Unit, bool>("boss");

    private static readonly AccessTools.FieldRef<Character, Vector3> MoveDirectionRef =
        AccessTools.FieldRefAccess<Character, Vector3>("Direction");

    private static readonly AccessTools.FieldRef<可拾取物, bool> RoomRewardRef =
        AccessTools.FieldRefAccess<可拾取物, bool>("允许执行存档相关");

    private static readonly AccessTools.FieldRef<Rogue.Game, Rogue.Map> MapRef =
        AccessTools.FieldRefAccess<Rogue.Game, Rogue.Map>("map");

    public static UnitAttributesManager GetAttributes(this Unit unit) => AttributesRef(unit);

    public static Buff_Manager GetBuffs(this Unit unit) => BuffsRef(unit);

    public static UnitEvent GetEvents(this Unit unit) => EventsRef(unit);

    public static bool IsUndying(this Unit unit) => UndyingRef(unit);

    public static bool IsBoss(this Unit unit) => BossRef(unit);

    // 相当于按住方向键，传入零向量表示松开。
    public static void SetMoveDirection(this Character character, Vector3 direction) => MoveDirectionRef(character) = direction;

    // 游戏只给清场后生成的本关奖励打上这个标记，领取后才会开门。
    public static bool IsRoomReward(this 可拾取物 item) => RoomRewardRef(item);

    public static Rogue.Map GetMap(this Rogue.Game game) => MapRef(game);

    // 游戏数据中只有 Boss 等少数单位填了名字，其余都是占位符，只能用 id 区分。
    public static string GetDisplayName(this Rogue.Data.Unit data)
    {
        return string.IsNullOrEmpty(data.name) || data.name == PlaceholderName ? data.id : data.name;
    }
}
