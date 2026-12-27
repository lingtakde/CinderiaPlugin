using System.Collections.Generic;
using System.Linq;
using Rogue;
using CardData = Rogue.Data.MagicCard;

namespace CinderiaPlugin.Features.Spawning;

internal abstract class CardCatalogFeature : CatalogFeature<CardData>
{
    public abstract bool Includes(CardData card);

    protected override IEnumerable<CardData> Query(ExcelData excel)
    {
        return excel.magicCards
            .Where(card => !card.ban && Includes(card))
            .OrderBy(card => card.kind)
            .ThenBy(card => card.ItemLv)
            .ThenBy(card => card.name);
    }
}
