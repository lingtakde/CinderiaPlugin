namespace CinderiaPlugin.Features;

internal interface IFeature
{
    string Name { get; }
    void Update();
}
