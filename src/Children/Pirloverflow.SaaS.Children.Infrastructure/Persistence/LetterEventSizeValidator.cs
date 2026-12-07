using System.Text;
using Muflone;
using Muflone.Persistence.Sql.Helpers;
using Pirloverflow.SaaS.Children.Domain.Letters;

namespace Pirloverflow.SaaS.Children.Infrastructure.Persistence;

public sealed class LetterEventSizeValidator : ILetterEventSizeValidator
{
    private const int MaximumColumnBytes = 200 * 1024;

    public void Validate(Letter letter, Guid commitId)
    {
        ArgumentNullException.ThrowIfNull(letter);
        var headers = new Dictionary<string, object>
        {
            ["CommitId"] = commitId,
            ["CommitDate"] = DateTime.UtcNow,
            ["AggregateClrTypeName"] = letter.GetType().AssemblyQualifiedName!
        };
        foreach (var @event in ((IAggregate)letter).GetUncommittedEvents())
        {
            var data = RepositoryHelper.ToEventData(Guid.NewGuid(), @event, headers);
            if (Encoding.UTF8.GetByteCount(data.Data) > MaximumColumnBytes
                || Encoding.UTF8.GetByteCount(data.Metadata) > MaximumColumnBytes)
            {
                throw new LetterEventTooLargeException();
            }
        }
    }
}
