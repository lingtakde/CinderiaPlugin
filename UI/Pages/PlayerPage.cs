using System;
using System.Linq;
using UnityEngine;
using CinderiaPlugin.Core;
using CinderiaPlugin.Features.Player;
using CinderiaPlugin.UI.Rendering;
using CinderiaPlugin.UI.Theme;
using CinderiaPlugin.UI.Widgets;
using static CinderiaPlugin.UI.Widgets.Controls;

namespace CinderiaPlugin.UI.Pages;

internal sealed class PlayerPage : MenuPage
{
    private const float MinTimeScale = 0.1f;
    private const float MaxTimeScale = 10f;

    // 基础值为 0 的属性乘倍率没有效果，改为直接增加。
    private static readonly (string Name, string Label, UiIcon Icon, float Amount, bool Additive)[] QuickAttributes =
    {
        ("攻击力", "攻击力", UiIcon.Dagger, 100f, false),
        ("攻速", "攻击速度", UiIcon.Chevrons, 10f, false),
        ("移速", "移动速度", UiIcon.Wind, 5f, false),
        ("暴击率", "暴击率", UiIcon.Target, 10f, false),
        ("暴击伤害", "暴击伤害", UiIcon.Impact, 5f, false),
        ("护甲", "护甲", UiIcon.Armor, 100f, true),
        ("闪避率", "闪避率", UiIcon.Dodge, 0.5f, true),
        ("吸血", "吸血", UiIcon.Drop, 0.1f, true),
        ("射程", "额外射程", UiIcon.Arrow, 5f, true),
        ("增加冲刺次数", "额外冲刺", UiIcon.Dash, 5f, true)
    };

    private static readonly string[] ActionLabels = QuickAttributes
        .Select(attr => $"{(attr.Additive ? "+" : "×")}{attr.Amount}").ToArray();
    private static readonly float[] TimeScalePresets = { 0.2f, 0.5f, 1f, 2f, 5f };
    private static readonly string[] TimeScaleLabels = TimeScalePresets.Select(preset => $"{preset}x").ToArray();

    private readonly Tabs tabs = new Tabs("状态与常用属性", "全部属性");
    private readonly SearchableList<string> list;
    private readonly float[] attributeValues = new float[QuickAttributes.Length];
    private readonly string[] attributeTexts = new string[QuickAttributes.Length];
    private readonly double[] changedAt = new double[QuickAttributes.Length];
    private readonly bool[] modified = new bool[QuickAttributes.Length];
    private bool hasPlayer;
    private float hp, hpMax, mp, mpMax;

    public PlayerPage()
    {
        list = new SearchableList<string>(name => name, name => $"默认 {Attributes.GetDefault(name):0.##}")
        {
            Actions = DrawActions,
            Badge = name => hasPlayer ? Format(Attributes.Get(name)) : "—",
            Tint = name => Attributes.IsModified(name) ? UiPalette.AccentText : UiPalette.TextMuted,
            Prompt = "单击一项后修改数值",
            SearchHint = "搜索属性名"
        };
    }

    public override string Title => "玩家";

    public override string Description => "生存、属性与时间流速，点击数值可以直接输入";

    private static AttributeFeature Attributes => CheatApp.Features.Get<AttributeFeature>();

    public override void Draw()
    {
        // 玩家可能在场景切换时被销毁，本帧的布局和读数以 Layout 时为准，按钮数量也在一轮事件中保持不变。
        if (Event.current.type == EventType.Layout)
        {
            ReadPlayer();
            for (var i = 0; i < QuickAttributes.Length; i++) ReadAttribute(i);
        }

        tabs.Draw();
        if (tabs.Current == 0)
        {
            DrawStatus(CheatApp.Features.Get<PlayerFeature>());
            DrawQuickAttributes();
            return;
        }

        using (Card("全部属性", "修改过的数值会变色", GUILayout.ExpandHeight(true)))
        {
            list.Draw(Attributes.Items);
        }
    }

    private void ReadPlayer()
    {
        var player = GameAccess.Player;
        hasPlayer = player;
        if (!hasPlayer) return;

        hp = player.hp本地预测是这个数;
        hpMax = player.HpMax;
        mp = player.Mp;
        mpMax = player.MpMax;
    }

    private void ReadAttribute(int index)
    {
        var name = QuickAttributes[index].Name;
        var value = Attributes.Get(name);
        modified[index] = Attributes.IsModified(name);
        if (attributeTexts[index] != null && attributeValues[index] == value) return;

        changedAt[index] = attributeTexts[index] == null ? double.NegativeInfinity : UiMotion.Now;
        attributeValues[index] = value;
        attributeTexts[index] = Format(value);
    }

    private void DrawStatus(PlayerFeature feature)
    {
        var config = CheatApp.Config;
        using (Card("生存状态", out var header))
        {
            var status = Row(58f);
            if (hasPlayer)
            {
                if (Button(header.Take(92f, 30f), "满血满蓝", UiTheme.PrimaryButton)) feature.FullHeal();

                var (left, right) = Halves(status);
                ProgressBar(left, "生命", GameImage.FromPackage("生命"), hp, hpMax, UiPalette.Health, UiPalette.HealthDeep);
                ProgressBar(right, "魔力", GameImage.FromPackage("魔力"), mp, mpMax, UiPalette.Mana, UiPalette.ManaDeep);
            }
            else
            {
                Label(status, "尚未进入游戏，进入后可查看状态和修改属性", UiTheme.Hint);
            }

            Space();
            var (god, mana) = Halves(Row(46f));
            Toggle(god, "上帝模式", "免疫所有伤害", config.GodMode);
            Toggle(mana, "无限魔力", feature.IsSummoner ? "战斗中会持续召唤狼" : "魔力保持全满", config.InfiniteMana);
            DrawTimeScale(feature);
        }
    }

    private static void DrawTimeScale(PlayerFeature feature)
    {
        var slots = new RowSlots(Row(46f));
        var presets = slots.Take(240f, 32f, 24f);
        var row = slots.Rest;
        Label(row, "时间流速", UiTheme.Label);
        row.xMin += UiTheme.Px(88f);

        var current = feature.TimeScale;
        var active = Array.FindIndex(TimeScalePresets, preset => Mathf.Approximately(preset, current));
        var clicked = Segmented(presets, active, TimeScaleLabels);
        var selected = Slider(row, "时间流速", current, MinTimeScale, MaxTimeScale, $"{current:0.##}x");
        if (clicked != active) selected = TimeScalePresets[clicked];
        if (!Mathf.Approximately(selected, current)) feature.TimeScale = selected;
    }

    private void DrawQuickAttributes()
    {
        using (Card("常用属性", out var header))
        {
            if (Button(header.Take(92f, 30f), "全部增强", UiTheme.PrimaryButton))
            {
                for (var i = 0; i < QuickAttributes.Length; i++) Boost(i);
            }

            if (modified.Contains(true) && Button(header.Take(92f, 30f), "全部重置"))
            {
                for (var i = 0; i < QuickAttributes.Length; i++)
                {
                    if (modified[i]) Attributes.Reset(QuickAttributes[i].Name);
                }
            }

            Label(header.Rest, "点击数值可以直接输入", UiTheme.HintRight);
            var rows = (QuickAttributes.Length + 1) / 2;
            for (var i = 0; i < rows; i++)
            {
                var (left, right) = Halves(Row(42f));
                DrawAttribute(i, left);
                if (i + rows < QuickAttributes.Length) DrawAttribute(i + rows, right);
            }
        }
    }

    private void DrawAttribute(int index, Rect cell)
    {
        var (name, label, icon, _, _) = QuickAttributes[index];
        // 数值变化时先闪亮再冷却，修改过的属性保持余烬色。
        var heat = UiMotion.Enabled ? Mathf.Clamp01(1f - (float)(UiMotion.Now - changedAt[index]) / 0.8f) : 0f;
        var color = Color.Lerp(modified[index] ? UiPalette.AccentText : UiPalette.Text, UiPalette.Flame, heat);
        if (Event.current.type == EventType.Repaint)
        {
            Surfaces.Fill(new Rect(cell.x, cell.yMax - UiTheme.LineWidth, cell.width, UiTheme.LineWidth), UiPalette.Divider);
            var size = UiTheme.Icons.Size;
            UiTheme.Icons.Draw(new Rect(cell.x, Mathf.Round(cell.center.y - size / 2f), size, size), icon,
                modified[index] ? color : UiPalette.TextFaint);
        }

        Label(new Rect(cell.x + UiTheme.Px(30f), cell.y, UiTheme.Px(60f), cell.height), label, UiTheme.Label);
        var slots = new RowSlots(cell);
        if (Button(slots.Take(62f, 28f, 14f), ActionLabels[index], UiTheme.AttributeButton)) Boost(index);

        if (!hasPlayer)
        {
            DrawText(slots.Rest, "—", UiTheme.ListValue, UiPalette.TextFaint);
            return;
        }

        if (Readout(slots.Take(100f, 30f, 0f), name, attributeTexts[index], attributeValues[index], color, out var typed))
        {
            Attributes.Set(name, (float)typed);
        }

        if (modified[index] && Button(slots.Take(46f, 28f), "重置", UiTheme.GhostButton)) Attributes.Reset(name);
    }

    private static void Boost(int index)
    {
        var (name, _, _, amount, additive) = QuickAttributes[index];
        if (additive) Attributes.Add(name, amount);
        else Attributes.Multiply(name, amount);
    }

    // 默认值为 0 的属性只能增加，其余的可以翻倍。
    private void DrawActions(ref RowSlots slots, string name)
    {
        var attributes = Attributes;
        var value = attributes.Get(name);
        if (NumberBox(slots.Take(120f), name, Format(value), value, out var typed)) attributes.Set(name, (float)typed);

        if (attributes.GetDefault(name) == 0f)
        {
            if (Button(slots.Take(52f), "+10")) attributes.Add(name, 10f);
            if (Button(slots.Take(52f), "+1")) attributes.Add(name, 1f);
        }
        else
        {
            if (Button(slots.Take(52f), "×10")) attributes.Multiply(name, 10f);
            if (Button(slots.Take(52f), "×2")) attributes.Multiply(name, 2f);
        }

        if (attributes.IsModified(name) && Button(slots.Take(60f), "重置")) attributes.Reset(name);
    }

    private static string Format(float value) => value.ToString(Mathf.Abs(value) < 10000000f ? "F2" : "G5");
}
