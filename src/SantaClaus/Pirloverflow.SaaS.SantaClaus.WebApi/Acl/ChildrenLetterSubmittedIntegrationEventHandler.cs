using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using Muflone.Messages.Events;
using Pirloverflow.SaaS.Children.IntegrationEvents;

namespace Pirloverflow.SaaS.SantaClaus.WebApi.Acl;

public sealed class ChildrenLetterSubmittedIntegrationEventHandler(
    ILoggerFactory loggerFactory)
    : IntegrationEventHandlerAsync<ChildrenLetterSubmitted>(loggerFactory)
{
    // Hard-coded email settings. Move these to configuration/secrets later.
    private const string SmtpHost = "localhost";
    private const int SmtpPort = 587;
    private const bool SmtpUseStartTls = true;
    private const string SmtpUser = "santaclaus@pirloverflow.local";
    private const string SmtpPassword = "change-me";

    private const string SenderName = "Santa Claus";
    private const string SenderAddress = "santaclaus@pirloverflow.local";
    private const string ReceiverName = "Santa's Workshop";
    private const string ReceiverAddress = "workshop@pirloverflow.local";

    public override async Task HandleAsync(
        ChildrenLetterSubmitted @event,
        CancellationToken cancellationToken = default)
    {
        Console.WriteLine($"EventId: {@event.MessageId} - AggregateId: {@event.AggregateId.Value}");

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(SenderName, SenderAddress));
        message.To.Add(new MailboxAddress(ReceiverName, ReceiverAddress));
        message.Subject = $"New letter from {@event.Data.ChildName}";

        var wishes = @event.Data.Wishes.Count == 0
            ? "(no wishes listed)"
            : string.Join(Environment.NewLine, @event.Data.Wishes.Select(w => $"- {w.OriginalText}"));

        message.Body = new TextPart("plain")
        {
            Text =
                $"A new letter has been submitted.{Environment.NewLine}{Environment.NewLine}" +
                $"Child: {@event.Data.ChildName} ({@event.Data.ChildEmail}){Environment.NewLine}" +
                $"Letter: {@event.Data.OriginalText}{Environment.NewLine}{Environment.NewLine}" +
                $"Wishes:{Environment.NewLine}{wishes}"
        };

        using var client = new SmtpClient();
        await client.ConnectAsync(
            SmtpHost,
            SmtpPort,
            SmtpUseStartTls ? SecureSocketOptions.StartTls : SecureSocketOptions.Auto,
            cancellationToken);
        await client.AuthenticateAsync(SmtpUser, SmtpPassword, cancellationToken);
        await client.SendAsync(new SendRequest(message), cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
    }
}
