using System;
using System.Linq;
using UnityEngine;
using CinderiaPlugin.Core;
using CardData = Rogue.Data.MagicCard;

namespace CinderiaPlugin.Features.Inventory;

// 卡牌的显示文字、图标和使用条件。
internal static class CardInfo
{
    private static readonly char[] LineBreaks = { '\r', '\n' };
    private static readonly char[] Digits = "0123456789".ToCharArray();

    public static string GetLabel(CardData card) => string.IsNullOrEmpty(card.name) ? card.id : card.name;

    public static string GetDetail(CardData card)
    {
        // color 是拾取时校验的角色名。同名技能和符文可以按角色区分和搜索。
        var kind = card.kind == "技能" ? "主动技能" : GetUpgradedSkill(card) != null ? "技能升级" : card.kind;
        var detail = GetLabel(card) == card.id ? kind : $"{kind} · {card.id}";
        return string.IsNullOrEmpty(card.color) || card.id.Contains(card.color)
            ? detail
            : $"{card.color} · {detail}";
    }

    // 道具的说明以属性开头，效果写在“》”之后，属性在列表里已经显示过。左键和右键用“☆”分隔简述和详述，这里取简述。
    public static string Describe(CardData card)
    {
        var text = card.introduce ?? "";
        text = text.Substring(text.IndexOf('》') + 1).Split('☆')[0];
        return string.Join("  ", text.Split(LineBreaks, StringSplitOptions.RemoveEmptyEntries).Select(line => line.Trim()));
    }

    // 技能升级没有自己的图标，用所属技能的。
    public static Sprite GetIcon(CardData card) => GameAccess.GetCardIcon(GetUpgradedSkill(card) ?? card);

    // 主动技能的升级也是卡牌，编号是技能编号加上数字。返回所属的技能，不是升级时返回空。
    public static CardData GetUpgradedSkill(CardData card)
    {
        if (card.kind != "其他") return null;
        var skill = GameAccess.Excel.GetMagicCard(card.id.TrimEnd(Digits));
        return skill?.kind == "技能" ? skill : null;
    }

    // 玩家未加载时不知道是哪个角色，视为都能用。
    public static bool IsUsable(CardData card)
    {
        var player = GameAccess.Player;
        return !player || string.IsNullOrEmpty(card.color) || card.color == player.data.id;
    }
}
