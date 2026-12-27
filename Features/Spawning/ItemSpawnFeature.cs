using CardData = Rogue.Data.MagicCard;

namespace CinderiaPlugin.Features.Spawning;

internal sealed class ItemSpawnFeature : CardCatalogFeature
{
    public override string Name => "道具";

    // 与游戏的道具悬浮窗一样读取基础属性，描述文字里的数值有时与表中实际加成不同。
    public string GetBonuses(CardData card)
    {
        var text = "";
        Append("力量", card.strength);
        Append("敏捷", card.agility);
        Append("精神", card.intelligence);
        return text;

        void Append(string name, int value)
        {
            if (value == 0) return;
            if (text.Length > 0) text += "   ";
            text += $"{name} {value:+0;-0}";
        }
    }

    public override bool Includes(CardData card) => card.kind == "道具";
}
