using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using Muflone.Messages.Events;
using Pirloverflow.SaaS.Children.IntegrationEvents;

namespace Pirloverflow.SaaS.SantaClaus.WebApi.Acl;

public sealed class ChildrenLetterSubmittedIntegrationEventHandler(
    IConfiguration configuration,
    ILoggerFactory loggerFactory)
    : IntegrationEventHandlerAsync<ChildrenLetterSubmitted>(loggerFactory)
{
    // Hard-coded email settings. Move these to configuration/secrets later.
    private readonly string _smtpHost = configuration["MailKit:SmtpHost"]!;
    private readonly int _smtpPort = 587;
    private readonly bool _smtpUseStartTls = true;
    private readonly string _smtpUser = configuration["MailKit:SmtpUser"]!;
    private readonly string _smtpPassword = configuration["MailKit:SmtpPassword"]!;

    private readonly string _senderName = "Santa Claus";
    private readonly string _senderAddress = configuration["MailKit:SenderAddress"]!;
    private readonly string _receiverName = "Santa's Workshop";
    private readonly string _receiverAddress = configuration["MailKit:ReceiverAddress"]!;

    public override async Task HandleAsync(
        ChildrenLetterSubmitted @event,
        CancellationToken cancellationToken = default)
    {
        Console.WriteLine($"EventId: {@event.MessageId} - AggregateId: {@event.AggregateId.Value}");

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(_senderName, _senderAddress));
        message.To.Add(new MailboxAddress(_receiverName, _receiverAddress));
        message.Subject = $"New letter from SantaCloud for {@event.Data.ChildName}";

        var wishes = @event.Data.Wishes.Count == 0
            ? "(no wishes listed)"
            : string.Join(Environment.NewLine, @event.Data.Wishes.Select(w => $"- {w.OriginalText}"));

        message.Body = new TextPart("plain")
        {
            Text =
                $"Ciao {@event.Data.ChildName} {Environment.NewLine}" +
                $"Sono lieto di confermarti che i tuoi desideri: {Environment.NewLine}" +
                $"{Environment.NewLine}{wishes}" + 
                $"{Environment.NewLine}" +
                $"sono stati confermati. {Environment.NewLine}" + 
                $"I miei Elfi li stanno caricando sulla slitta. {Environment.NewLine}" +
                $"{Environment.NewLine}" + 
                $"Santa Claus"
        };

        await using var client = new SmtpClient();
        await client.ConnectAsync(
            _smtpHost,
            _smtpPort,
            _smtpUseStartTls ? SecureSocketOptions.StartTls : SecureSocketOptions.Auto,
            cancellationToken);
        await client.AuthenticateAsync(_smtpUser, _smtpPassword, cancellationToken);
        await client.SendAsync(new SendRequest(message), cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
    }
}
