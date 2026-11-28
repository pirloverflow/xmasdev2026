namespace Pirloverflow.SaaS.Children.Testing;

public sealed class LiveChildrenStreamingFactAttribute : FactAttribute
{
    public LiveChildrenStreamingFactAttribute()
    {
        if (!string.Equals(
                Environment.GetEnvironmentVariable("CHILDREN_TEST_STREAMING_ADAPTER_ENABLED"),
                "true",
                StringComparison.OrdinalIgnoreCase))
        {
            Skip = "Set CHILDREN_TEST_STREAMING_ADAPTER_ENABLED=true with dedicated source, target, and checkpoint resources to execute this live gate.";
        }
    }
}
