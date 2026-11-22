using Pirloverflow.SaaS.Children.Application.SubmitLetter;
using Pirloverflow.SaaS.Children.IntegrationEvents;

namespace Pirloverflow.SaaS.Children.UnitTests.Application;

public sealed class IntegrationEventSerializerTests
{
    [Fact]
    public void Serialize_accepts_131072_utf8_bytes_and_rejects_the_next_byte()
    {
        var serializer = new IntegrationEventSerializer();
        var payloadAtLimit = CreateEventAtSerializedSize(serializer, IntegrationEventSerializer.MaximumPayloadBytes);

        var serialized = serializer.Serialize(payloadAtLimit);

        Assert.Equal(131072, serialized.PayloadUtf8.Length);
        var oneByteOver = payloadAtLimit with
        {
            Data = payloadAtLimit.Data with { OriginalText = payloadAtLimit.Data.OriginalText + "a" }
        };
        Assert.Throws<IntegrationEventTooLargeException>(() => serializer.Serialize(oneByteOver));
    }

    private static ChildrenLetterSubmittedV1 CreateEventAtSerializedSize(
        IntegrationEventSerializer serializer,
        int targetSize)
    {
        var integrationEvent = new ChildrenLetterSubmittedV1(
            Guid.Parse("11111111-1111-1111-1111-111111111111"),
            new DateTimeOffset(2026, 12, 24, 18, 30, 0, TimeSpan.Zero),
            Guid.Parse("22222222-2222-2222-2222-222222222222"),
            Guid.Parse("33333333-3333-3333-3333-333333333333"),
            new ChildrenLetterSubmittedData("Bambino", "bambino@example.invalid", string.Empty));

        const string escapedUnicode = "雪\"\\";
        var lower = 0;
        var upper = targetSize;
        while (lower < upper)
        {
            var candidateLength = lower + ((upper - lower + 1) / 2);
            var candidateText = string.Concat(Enumerable.Repeat(escapedUnicode, candidateLength));
            var candidate = integrationEvent with
            {
                Data = integrationEvent.Data with { OriginalText = candidateText }
            };
            var withinLimit = false;
            try
            {
                withinLimit = serializer.Serialize(candidate).PayloadUtf8.Length <= targetSize;
            }
            catch (IntegrationEventTooLargeException)
            {
            }

            if (withinLimit)
            {
                lower = candidateLength;
            }
            else
            {
                upper = candidateLength - 1;
            }
        }

        var escapedText = string.Concat(Enumerable.Repeat(escapedUnicode, lower));
        var escapedEvent = integrationEvent with
        {
            Data = integrationEvent.Data with { OriginalText = escapedText }
        };
        var paddingLength = targetSize - serializer.Serialize(escapedEvent).PayloadUtf8.Length;
        return integrationEvent with
        {
            Data = integrationEvent.Data with
            {
                OriginalText = escapedText + new string('a', paddingLength)
            }
        };
    }
}
