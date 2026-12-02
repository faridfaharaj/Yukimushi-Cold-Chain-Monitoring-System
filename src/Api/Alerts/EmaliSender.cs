using System.Net;
using System.Net.Mail;

namespace Api.Alerts;

public class EmailSender
{
    private readonly IConfiguration _config;

    public EmailSender(IConfiguration config)
    {
        _config = config;
    }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_config["Smtp:Host"]);

    public async Task SendAsync(
        IEnumerable<string> to,
        string subject,
        string body,
        CancellationToken cancellationToken
    )
    {
        string host = _config["Smtp:Host"]!;
        int port = _config.GetValue("Smtp:Port", 587);
        bool ssl = _config.GetValue("Smtp:EnableSsl", true);
        string? user = _config["Smtp:User"];
        string? password = _config["Smtp:Password"];
        string from = _config["Smtp:From"] ?? user ?? "alerts@yukimushi.org";

        using var message = new MailMessage
        {
            From = new MailAddress(from),
            Subject = subject,
            Body = body,
        };
        foreach (string address in to)
        {
            message.To.Add(address);
        }

        using var client = new SmtpClient(host, port) { EnableSsl = ssl };
        if (!string.IsNullOrEmpty(user))
        {
            client.Credentials = new NetworkCredential(user, password);
        }

        await client.SendMailAsync(message, cancellationToken);
    }
}
