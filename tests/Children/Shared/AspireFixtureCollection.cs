namespace Pirloverflow.SaaS.Children.Testing;

public static class AspireFixtureCollection
{
    public const string Name = "Azure-backed Children tests";
}

[CollectionDefinition(AspireFixtureCollection.Name, DisableParallelization = true)]
public sealed class AspireFixtureCollectionDefinition;
