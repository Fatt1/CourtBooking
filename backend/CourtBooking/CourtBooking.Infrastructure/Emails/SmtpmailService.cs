using System.Net;
using System.Net.Mail;
using System.Text;
using CourtBooking.Application.Abstractions.Emails;
using CourtBooking.Domain;
using Microsoft.Extensions.Configuration;

namespace CourtBooking.Infrastructure.Emails;

public sealed class SmtpmailService(IConfiguration configuration) : IEmailService
{
    public async Task SendEmailAsync(string toEmail, string subject, string body, CancellationToken ct = default)
    {
        var username = configuration["Smtp:Username"];
        var password = configuration["Smtp:Password"];
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
        {
            throw new EmailDeliveryException("SMTP requires Smtp:Username and Smtp:Password.");
        }

        using var email = new MailMessage(username, toEmail, subject, body)
        {
            SubjectEncoding = Encoding.UTF8,
            BodyEncoding = Encoding.UTF8
        };

        using var smtp = new SmtpClient("smtp.gmail.com", 587)
        {
            EnableSsl = true,
            Credentials = new NetworkCredential(username, password.Replace(" ", string.Empty))
        };

        try
        {
            await smtp.SendMailAsync(email, ct);
        }
        catch (SmtpException ex)
        {
            ct.ThrowIfCancellationRequested();
            throw new EmailDeliveryException("SMTP could not send the email.", ex);
        }
    }
}
