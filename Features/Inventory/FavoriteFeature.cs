using System;
using System.Collections.Generic;
using System.Linq;
using Rogue;
using UnityEngine;
using CinderiaPlugin.Core;
using CinderiaPlugin.Core.Logging;
using CardData = Rogue.Data.MagicCard;

namespace CinderiaPlugin.Features.Inventory;

// 收藏的卡牌和想要的数量，保存在配置里，每局都能一次补齐。
internal sealed class FavoriteFeature : IFeature
{
    // 每获取一张卡，游戏都会刷新整个界面。一次要很多张时分到多帧里完成，画面不会卡住。
    private const float FrameBudget = 0.006f;

    // 一套配置包括的类型，收藏也按这个顺序排列。技能升级的类型是“其他”，要排在技能后面。
    private static readonly string[] Loadout =
    {
        "道具", "左键", "右键", "技能", "其他", "左键符文", "右键符文", "冲刺符文", "通用符文"
    };

    private readonly Dictionary<string, int> counts = new Dictionary<string, int>();
    private readonly Queue<CardData> pending = new Queue<CardData>();
    private readonly HashSet<string> requested = new HashSet<string>();

    private int acquired;
    private int blocked;
    private string problem;
    private ExcelData loadedFrom;
    private IReadOnlyList<CardData> items = Array.Empty<CardData>();

    public FavoriteFeature()
    {
        foreach (var entry in CheatApp.Config.FavoriteCards.Value.Split(','))
        {
            var parts = entry.Split('*');
            if (parts[0].Length == 0) continue;
            counts[parts[0]] = parts.Length > 1 && int.TryParse(parts[1], out var count) ? Math.Max(count, 1) : 1;
        }
    }

    public string Name => "收藏";

    // 没有变化时返回同一个数组。
    public IReadOnlyList<CardData> Items
    {
        get
        {
            var excel = GameAccess.Excel;
            if (excel && !ReferenceEquals(excel, loadedFrom))
            {
                loadedFrom = excel;
                items = excel.magicCards.Where(Contains).OrderBy(GetOrder).ToArray();
            }

            return items;
        }
    }

    public bool Contains(CardData card) => counts.ContainsKey(card.id);

    // 想要的数量，没有收藏的按一张算。
    public int GetCount(CardData card) => counts.TryGetValue(card.id, out var count) ? count : 1;

    public void SetCount(CardData card, int count)
    {
        if (count == GetCount(card)) return;
        counts[card.id] = count;
        Save();
    }

    public void Toggle(CardData card, int count = 1)
    {
        var isAdded = !counts.Remove(card.id);
        if (isAdded) counts[card.id] = count;
        Save();
        if (!isAdded) LogBus.Info($"已取消收藏: {card.id}");
        else LogBus.Info(count > 1 ? $"已收藏: {card.id} ×{count}" : $"已收藏: {card.id}");
    }

    // 身上的道具、技能和符文都加入收藏，数量按现有的记。角色自带的卡、诅咒和祝福除外。
    public void AddOwned()
    {
        var owned = OwnedCards.Kinds.Where(card => IsLoadout(card) && OwnedCards.CanRemove(card)).ToList();
        if (owned.Count == 0)
        {
            LogBus.Warn("收藏: 身上还没有可以收藏的卡牌");
            return;
        }

        foreach (var card in owned) counts[card.id] = OwnedCards.Count(card);
        Save();
        LogBus.Info($"已收藏身上的 {owned.Count} 种卡牌");
    }

    public void Clear()
    {
        counts.Clear();
        Save();
        LogBus.Info("已清空收藏");
    }

    // 收藏过的补到想要的数量，其余的没有时要一张。
    public void Acquire(IEnumerable<CardData> cards)
    {
        if (!GameAccess.Player)
        {
            LogBus.Warn("获取失败: 玩家未加载");
            return;
        }

        if (pending.Count > 0) return;

        acquired = blocked = 0;
        requested.Clear();
        foreach (var card in cards.Where(CardInfo.IsUsable))
        {
            requested.Add(card.id);
            for (var i = OwnedCards.Count(card); i < GetCount(card); i++) pending.Enqueue(card);
        }

        if (pending.Count == 0) LogBus.Info("没有缺少的卡牌");
    }

    public void Update()
    {
        if (pending.Count == 0) return;

        var deadline = Time.realtimeSinceStartup + FrameBudget;
        do
        {
            if (CardAcquisition.TryFill(pending.Dequeue(), requested, out var reason)) acquired++;
            else if (blocked++ == 0) problem = reason;
        }
        while (pending.Count > 0 && Time.realtimeSinceStartup < deadline);

        if (pending.Count > 0) return;
        if (blocked == 0) LogBus.Info($"已获取 {acquired} 张卡牌");
        else LogBus.Warn($"已获取 {acquired} 张卡牌，还有 {blocked} 张没有拿到{(blocked > 1 ? "，例如" : ":")} {problem}");
    }

    private static bool IsLoadout(CardData card) =>
        card.kind == "其他" ? CardInfo.GetUpgradedSkill(card) != null : Array.IndexOf(Loadout, card.kind) >= 0;

    private static int GetOrder(CardData card)
    {
        var order = Array.IndexOf(Loadout, card.kind);
        return order < 0 ? Loadout.Length : order;
    }

    private void Save()
    {
        loadedFrom = null;
        CheatApp.Config.FavoriteCards.Value =
            string.Join(",", counts.Select(pair => pair.Value == 1 ? pair.Key : $"{pair.Key}*{pair.Value}"));
    }
}
