using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Rogue.Units;
using CinderiaPlugin.Core;
using CinderiaPlugin.Core.Logging;

namespace CinderiaPlugin.Features.Player;

// 角色身上的数值字段。大多没有公开的接口，只能用反射列出来直接读写。
internal sealed class FieldFeature : IFeature
{
    private static readonly Type[] Owners = { typeof(Character), typeof(Unit) };

    public string Name => "字段";

    public FieldInfo[] Fields { get; } = Owners
        .SelectMany(owner => owner.GetFields(AccessTools.allDeclared))
        .Where(field => !field.IsStatic && !field.IsInitOnly)
        .Where(field => field.FieldType == typeof(int) || field.FieldType == typeof(float))
        .ToArray();

    public void Update()
    {
    }

    public float Get(FieldInfo field)
    {
        var player = GameAccess.Player;
        return player ? Convert.ToSingle(field.GetValue(player)) : 0f;
    }

    public void Set(FieldInfo field, double value)
    {
        var player = GameAccess.Player;
        if (!player)
        {
            LogBus.Warn("字段: 玩家未加载");
            return;
        }

        var limit = field.FieldType == typeof(int) ? (double)int.MaxValue : float.MaxValue;
        value = Math.Max(-limit, Math.Min(limit, value));
        var before = field.GetValue(player);
        field.SetValue(player, Convert.ChangeType(value, field.FieldType));
        LogBus.Info($"{field.Name}: {before} → {field.GetValue(player)}");
    }
}
