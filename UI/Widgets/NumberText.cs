using System;
using System.Globalization;
using System.Linq;

namespace CinderiaPlugin.UI.Widgets;

// 输入框里的数字。除了普通写法，还支持全角数字、千分位逗号，以及“1.5万”“2亿”“300k”这样的单位。
internal static class NumberText
{
    private const NumberStyles Plain = NumberStyles.Float | NumberStyles.AllowThousands;

    // 读数后面的单位，跟着输入进来时忽略。
    private static readonly char[] Suffixes = { '%', 'x', 'X', '×', '倍', '秒' };

    // 游戏里的小数都是 float，按 float 的精度转换才不会带出多余的尾数。
    public static string Format(double value) => value == Math.Floor(value)
        ? value.ToString("0", CultureInfo.InvariantCulture)
        : ((float)value).ToString("0.######", CultureInfo.InvariantCulture);

    // 超出范围时取最接近的整数，避免溢出成负数。
    public static int ToInt(double value) => (int)Math.Max(int.MinValue, Math.Min(int.MaxValue, Math.Round(value)));

    public static bool TryParse(string text, out double value)
    {
        text = string.Concat(text.Where(letter => !char.IsWhiteSpace(letter)).Select(ToHalfWidth)).TrimEnd(Suffixes);
        if (!double.TryParse(text, Plain, CultureInfo.InvariantCulture, out value) && !TryParseUnits(text, out value))
        {
            return false;
        }

        return !double.IsNaN(value) && !double.IsInfinity(value);
    }

    // 数字和单位可以连写，例如“3千万”“1亿2000万”。
    private static bool TryParseUnits(string text, out double value)
    {
        value = 0d;
        var isNegative = text.StartsWith("-");
        var index = isNegative ? 1 : 0;
        if (index == text.Length) return false;

        while (index < text.Length)
        {
            var start = index;
            while (index < text.Length && (char.IsDigit(text[index]) || text[index] is '.' or ',')) index++;
            if (!double.TryParse(text.Substring(start, index - start), Plain, CultureInfo.InvariantCulture, out var part)) return false;

            while (index < text.Length && GetUnit(text[index]) is var unit && unit > 0d)
            {
                part *= unit;
                index++;
            }

            value += part;
        }

        if (isNegative) value = -value;
        return true;
    }

    private static double GetUnit(char unit) => unit switch
    {
        '百' => 1e2,
        '千' or 'k' or 'K' => 1e3,
        '万' or 'w' or 'W' => 1e4,
        'm' or 'M' => 1e6,
        '亿' => 1e8,
        _ => 0d
    };

    private static char ToHalfWidth(char letter) => letter switch
    {
        '。' => '.',
        >= '！' and <= '～' => (char)(letter - '！' + '!'),
        _ => letter
    };
}
