using Muflone.Core;

namespace Pirloverflow.SaaS.Children.Domain.Letters;

public sealed class LetterId(string value) : DomainId(value)
{
    public static LetterId New() => new(Guid.NewGuid().ToString());
}
