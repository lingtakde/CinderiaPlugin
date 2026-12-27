using CardData = Rogue.Data.MagicCard;

namespace CinderiaPlugin.Features.Spawning;

internal sealed class RuneSpawnFeature : CardCatalogFeature
{
    public override string Name => "符文";

    public override bool Includes(CardData card) => card.kind.Contains("符文");
}
