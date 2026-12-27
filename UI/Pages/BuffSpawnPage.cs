using System;
using UnityEngine;
using CinderiaPlugin.Core;
using CinderiaPlugin.Features.Spawning;
using CinderiaPlugin.UI.Theme;
using CinderiaPlugin.UI.Widgets;
using static CinderiaPlugin.UI.Widgets.Controls;
using BuffData = Rogue.Data.Buff;

namespace CinderiaPlugin.UI.Pages;

internal sealed class BuffSpawnPage : MenuPage
{
    private const int MaxStacks = 9999;
    private const float MaxDuration = 99999f;

    private static readonly float[] Durations = { BuffSpawnFeature.DefaultDuration, 30f, 600f, BuffSpawnFeature.Permanent };
    private static readonly string[] DurationLabels = { "默认", "30 秒", "10 分钟", "永久" };

    // 大多数 Buff 没有自己的图标，按名称和编号里的词归类，排在前面的优先。
    private static readonly (string[] Words, UiIcon Icon, Color Ink)[] Kinds =
    {
        (new[] { "毒" }, UiIcon.Drop, UiPalette.Poison),
        (new[] { "冰", "冻", "霜", "寒", "雪", "减速" }, UiIcon.Snow, UiPalette.Frost),
        (new[] { "燃烧", "火", "焚", "炎" }, UiIcon.Flame, UiPalette.Fire),
        (new[] { "雷", "电" }, UiIcon.Bolt, UiPalette.Storm),
        (new[] { "暴击", "暴伤" }, UiIcon.Target, UiPalette.Gold),
        (new[] { "攻速", "射速" }, UiIcon.Chevrons, UiPalette.Gold),
        (new[] { "冷却", "急速", "CD" }, UiIcon.Clock, UiPalette.Frost),
        (new[] { "移速", "变快" }, UiIcon.Wind, UiPalette.Frost),
        (new[] { "冲刺", "翻滚" }, UiIcon.Dash, UiPalette.Frost),
        (new[] { "护盾", "护甲", "减伤", "减免", "无敌", "霸体" }, UiIcon.Armor, UiPalette.Steel),
        (new[] { "闪避" }, UiIcon.Dodge, UiPalette.Steel),
        (new[] { "血", "治疗", "生命", "复活" }, UiIcon.Drop, UiPalette.Health),
        (new[] { "诅咒", "侵蚀", "处决", "死亡" }, UiIcon.Skull, UiPalette.Storm),
        (new[] { "射程", "箭", "飞刀", "弹" }, UiIcon.Arrow, UiPalette.Steel),
        (new[] { "攻", "伤", "力量" }, UiIcon.Dagger, UiPalette.AccentText)
    };

    private readonly SearchableList<BuffData> list;

    private bool activeOnly;
    private float duration = BuffSpawnFeature.DefaultDuration;
    private int stacks = 1;

    public BuffSpawnPage()
    {
        list = new SearchableList<BuffData>(
            labelSelector: buff => Feature.GetLabel(buff),
            detailSelector: buff => Feature.GetDetail(buff),
            onActivate: buff => Feature.Apply(buff.id, duration, stacks))
        {
            ActionLabel = "施加",
            Actions = DrawActions,
            Tools = DrawTools,
            Icon = GetIcon,
            Badge = buff => Feature.GetStatus(buff),
            Describe = buff => $"默认{(buff.duration > 0f ? $" {buff.duration:0.#} 秒" : "永久")}  {buff.description}"
        };
    }

    public override string Title => "Buff";

    public override string Description => "给自己施加任意 Buff，移除时会保留装备和角色自带的效果";

    private static BuffSpawnFeature Feature => CheatApp.Features.Get<BuffSpawnFeature>();

    public override void Draw()
    {
        using (Panel(GUILayout.ExpandHeight(true)))
        {
            Space(14f);
            DrawSettings();
            Space(12f);
            list.Draw(activeOnly ? Feature.Active : Feature.Items);
        }
    }

    // 双击和“施加”按钮使用的时长和层数。
    private void DrawSettings()
    {
        var slots = new RowSlots(Row(34f));
        stacks = Stepper(slots.Take(130f), "层数", stacks, 1, MaxStacks);
        Label(slots.Take(32f, gap: 24f), "层数", UiTheme.Label);

        var shown = duration > 0f ? $"{duration:0.#} 秒" : "自定义";
        if (NumberBox(slots.Take(92f), "时长", shown, Mathf.Max(duration, 0f), out var typed))
        {
            duration = Mathf.Clamp((float)typed, BuffSpawnFeature.Permanent, MaxDuration);
        }

        var row = slots.Rest;
        Label(row, "时长", UiTheme.Label);
        row.xMin += UiTheme.Px(44f);
        var active = Array.IndexOf(Durations, duration);
        var selected = Segmented(row, active, DurationLabels);
        if (selected != active) duration = Durations[selected];
    }

    private void DrawTools(ref RowSlots slots)
    {
        if (Button(slots.Take(84f), "移除临时")) Feature.RemoveTemporary();
        if (ToggleButton(slots.Take(84f), "仅身上的", activeOnly)) activeOnly = !activeOnly;
    }

    private static void DrawActions(ref RowSlots slots, BuffData buff)
    {
        if (Feature.CanRemove(buff) && Button(slots.Take(60f), "移除")) Feature.Remove(buff);
    }

    // 有图标的 Buff 在图标表加载完之前返回空图片，由列表稍后重试。
    private static GameImage GetIcon(BuffData buff)
    {
        if (!string.IsNullOrEmpty(buff.buffIcon)) return GameImage.FromSprite(GameAccess.GetBuffIcon(buff));

        foreach (var (words, icon, ink) in Kinds)
        {
            foreach (var word in words)
            {
                if (buff.id.Contains(word) || (buff.name ?? "").Contains(word)) return GameImage.FromIcon(icon, ink);
            }
        }

        return GameImage.FromIcon(UiIcon.Shield, UiPalette.TextFaint);
    }
}
