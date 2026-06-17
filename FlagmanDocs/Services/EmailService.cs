using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace FlagmanDocs.Services;

public interface IEmailService
{
    Task SendConfirmationCodeAsync(string toEmail, string recipientName, string code, string documentTitle);
    Task SendInvitationAsync(string toEmail, string organizationName, string inviteToken);
    Task SendDocumentNotificationAsync(string toEmail, string recipientName, string documentTitle, string senderName);
}

public class EmailService : IEmailService
{
    private readonly IConfiguration _config;
    private readonly ILogger<EmailService> _logger;

    public EmailService(IConfiguration config, ILogger<EmailService> logger)
    {
        _config = config;
        _logger = logger;
    }

    private async Task SendAsync(string toEmail, string toName, string subject, string htmlBody)
    {
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(
            _config["Email:SenderName"] ?? "Флагман",
            _config["Email:SenderAddress"] ?? "noreply@flagman.ru"
        ));
        message.To.Add(new MailboxAddress(toName, toEmail));
        message.Subject = subject;
        message.Body = new TextPart("html") { Text = htmlBody };

        try
        {
            using var client = new SmtpClient();
            await client.ConnectAsync(
                _config["Email:SmtpHost"] ?? "smtp.gmail.com",
                int.Parse(_config["Email:SmtpPort"] ?? "587"),
                SecureSocketOptions.StartTls
            );
            await client.AuthenticateAsync(
                _config["Email:Username"],
                _config["Email:Password"]
            );
            await client.SendAsync(message);
            await client.DisconnectAsync(true);
        }
        catch (Exception ex)
        {
            // В режиме разработки — логируем письмо в консоль
            _logger.LogWarning("Email not sent (dev mode). To: {Email}, Subject: {Subject}\n{Body}\nError: {Error}",
                toEmail, subject, htmlBody, ex.Message);
        }
    }

    public async Task SendConfirmationCodeAsync(
        string toEmail, string recipientName, string code, string documentTitle)
    {
        var body = $@"
            <h2>Подтверждение подписания документа</h2>
            <p>Здравствуйте, <strong>{recipientName}</strong>!</p>
            <p>Вы подписали документ: <strong>«{documentTitle}»</strong></p>
            <p>Ваш код подтверждения:</p>
            <h1 style='letter-spacing:8px; color:#1565C0;'>{code}</h1>
            <p>Введите этот код в приложении для завершения подписания.</p>
            <p>Код действителен 15 минут.</p>
        ";
        await SendAsync(toEmail, recipientName, $"Код подтверждения подписания: {code}", body);
    }

    public async Task SendInvitationAsync(string toEmail, string organizationName, string inviteToken)
    {
        var link = $"https://flagman.ru/invite/accept?token={inviteToken}";
        var body = $@"
            <h2>Приглашение в организацию</h2>
            <p>Вас приглашают вступить в организацию <strong>«{organizationName}»</strong>.</p>
            <p><a href='{link}' style='background:#1565C0;color:#fff;padding:10px 20px;border-radius:4px;text-decoration:none;'>
                Принять приглашение
            </a></p>
            <p>Или перейдите по ссылке: {link}</p>
            <p>Приглашение действительно 7 дней.</p>
        ";
        await SendAsync(toEmail, toEmail, $"Приглашение в организацию «{organizationName}»", body);
    }

    public async Task SendDocumentNotificationAsync(
        string toEmail, string recipientName, string documentTitle, string senderName)
    {
        var body = $@"
            <h2>Новый документ на подписание</h2>
            <p>Здравствуйте, <strong>{recipientName}</strong>!</p>
            <p>Пользователь <strong>{senderName}</strong> отправил вам документ на подписание:</p>
            <h3>«{documentTitle}»</h3>
            <p>Войдите в систему, чтобы ознакомиться с документом и подписать его.</p>
        ";
        await SendAsync(toEmail, recipientName, $"Документ на подписание: «{documentTitle}»", body);
    }
}
