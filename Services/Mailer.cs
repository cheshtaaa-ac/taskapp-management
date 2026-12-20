
using System.Net;
using System.Net.Mail;

namespace TaskApp.Services;

public class Mailer(IConfiguration cfg, ILogger<Mailer> log)
{
    public async Task Send(string to, string subject, string body)
    {
        if (cfg["Smtp:Host"] is not { } host)
        {
            log.LogInformation("Mail to {to}: {body}", to, body);
            return;
        }

        using var c = new SmtpClient(host, 587)
        {
            EnableSsl = true,
            Credentials = new NetworkCredential(
                cfg["Smtp:User"], cfg["Smtp:Pass"])
        };

        await c.SendMailAsync(
            new MailMessage(cfg["Smtp:User"]!, to, subject, body));
    }
}
