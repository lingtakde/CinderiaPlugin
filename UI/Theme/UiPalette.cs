using UnityEngine;

namespace CinderiaPlugin.UI.Theme;

// 小红斗篷上的炉火：底色是发黑的酒红，亮色从余烬一路烧到白热。
internal static class UiPalette
{
    public static readonly Color Window = Rgb(0x181015);
    public static readonly Color Sidebar = Rgb(0x100A0E);
    public static readonly Color Portrait = Rgb(0x2A0D16);

    public static readonly Color Panel = Rgb(0xFFE6DE, 0.034f);
    public static readonly Color PanelEdge = Rgb(0xFFDCD2, 0.085f);
    public static readonly Color Divider = Rgb(0xFFDCD2, 0.075f);
    public static readonly Color Well = Rgb(0x080406, 0.62f);
    public static readonly Color Control = Rgb(0x33262B);
    public static readonly Color ControlHover = Rgb(0x4A343B);
    public static readonly Color RowHover = Rgb(0xFFDCD2, 0.055f);

    public static readonly Color Text = Rgb(0xF7EEEA);
    public static readonly Color TextMuted = Rgb(0xC4B4B0);
    public static readonly Color TextFaint = Rgb(0x9C8A88);
    public static readonly Color OnAccent = Rgb(0xFFF8F2);

    public static readonly Color Accent = Rgb(0xC92B3E);
    public static readonly Color AccentHover = Rgb(0xE8434C);
    public static readonly Color AccentText = Rgb(0xFF9A7C);
    public static readonly Color Flame = Rgb(0xFFF1D2);
    public static readonly Color Thumb = Rgb(0x6B5257);
    public static readonly Color ThumbHover = Rgb(0xB06A64);

    public static readonly Color Health = Rgb(0xFF4048);
    public static readonly Color HealthDeep = Rgb(0x5E0A1C);
    public static readonly Color Mana = Rgb(0x4CC4FF);
    public static readonly Color ManaDeep = Rgb(0x123A78);
    public static readonly Color Heat = Rgb(0xFF6A3C);
    public static readonly Color HeatDeep = Rgb(0x7A1226);
    public static readonly Color Ghost = Rgb(0xE0A060);
    public static readonly Color Warning = Rgb(0xFFC46B);
    public static readonly Color Fire = Rgb(0xFF8A3C);
    public static readonly Color Frost = Rgb(0x86CBF2);
    public static readonly Color Storm = Rgb(0xC39BFF);
    public static readonly Color Poison = Rgb(0x96CF58);
    public static readonly Color Gold = Rgb(0xF2C45A);
    public static readonly Color Steel = Rgb(0xC9BFB6);
    public static readonly Color Error = Rgb(0xFF7B72);

    // 下标与道具的 ItemLv 对应：白、绿、蓝、紫、橙。
    public static readonly Color[] Rarity =
    {
        Rgb(0xD9D2CA), Rgb(0x7ED06A), Rgb(0x5CAEFF), Rgb(0xC07BFF), Rgb(0xFF9A3D)
    };

    // 依次为魂、书页、蜡烛、大理石、金币、碎片图标的辉光。
    public static readonly Color[] Resources =
    {
        Rgb(0x6FE0F0), Rgb(0xD8C9B0), Rgb(0xFF8A4A), Rgb(0x9FB4C8), Rgb(0xFFC04D), Rgb(0xB878FF)
    };

    // 游戏路标自带红光，辉光沿用同一颜色。
    public static readonly Color[] Signs = { Rgb(0xFF5A50) };

    // 卡牌按所属角色上色，没有归属的用主题红。
    public static Color ForCharacter(string name) => name switch
    {
        "小黄" => Gold,
        "小蓝" => Rgb(0x5CAEFF),
        "小绿" => Rgb(0x7ED06A),
        "小紫" => Storm,
        _ => AccentHover
    };

    public static Color WithAlpha(Color color, float alpha)
    {
        color.a *= alpha;
        return color;
    }

    private static Color Rgb(int hex, float alpha = 1f)
    {
        Color color = new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255);
        color.a = alpha;
        return color;
    }
}
