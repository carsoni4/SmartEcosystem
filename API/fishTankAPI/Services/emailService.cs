using MailKit.Net.Smtp;
using MimeKit;

namespace FISHTANKAPI.Services;
public class emailService
{
    private readonly IConfiguration _config;

    public emailService(IConfiguration config)
    {
        _config = config;
    }

    public async Task SendEmailAsync(string to, string subject, string body)
    {   
        var emailSettings = _config.GetSection("EmailSettings") ?? throw new InvalidOperationException("Invalid EmailSettings");
        var from = emailSettings["From"] ?? throw new InvalidOperationException("Invalid From");        
        var smtpServer = emailSettings["SmtpServer"] ?? throw new InvalidOperationException("Invalid SmtpServer");
        var username = emailSettings["Username"] ?? throw new InvalidOperationException("Invalid Username");
        var password = emailSettings["Password"] ?? throw new InvalidOperationException("Invalid Password");

        var email = new MimeMessage();
        email.From.Add(MailboxAddress.Parse(from));
        email.To.Add(MailboxAddress.Parse(to));
        email.Subject = subject;
        email.Body = new TextPart("html") { Text = body };

        if (!int.TryParse(emailSettings["Port"], out var port))
        {
            throw new InvalidOperationException("Invalid SMTP port configured.");
        }

        using var smtp = new SmtpClient();
        await smtp.ConnectAsync(smtpServer, port, MailKit.Security.SecureSocketOptions.StartTls).ConfigureAwait(false);
        await smtp.AuthenticateAsync(username, password);
        await smtp.SendAsync(email);
        await smtp.DisconnectAsync(true);
    }
}
