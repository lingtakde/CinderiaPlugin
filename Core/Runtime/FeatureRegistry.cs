using System.Collections.Generic;
using System.Linq;
using CinderiaPlugin.Features;

namespace CinderiaPlugin.Core.Runtime;

internal sealed class FeatureRegistry
{
    private readonly List<IFeature> features = new List<IFeature>();

    public void Register(IFeature feature)
    {
        if (feature != null)
        {
            features.Add(feature);
        }
    }

    public T Get<T>() where T : class, IFeature
    {
        return features.OfType<T>().First();
    }

    public void UpdateAll()
    {
        for (var i = 0; i < features.Count; i++)
        {
            features[i].Update();
        }
    }
}
