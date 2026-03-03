using System.Net;
using System.Net.Mail;

namespace BoutiqueApp.Services
{
    public class EmailSender
    {
        private readonly string _smtpHost;
        private readonly int _smtpPort;
        private readonly string _smtpUser;
        private readonly string _smtpPassword;
        private readonly string _fromEmail;

        public EmailSender(IConfiguration configuration)
        {
            var smtpSettings = configuration.GetSection("SmtpSettings");
            _smtpHost = smtpSettings["Host"] ?? throw new ArgumentNullException("SmtpSettings:Host not configured");
            _smtpPort = int.Parse(smtpSettings["Port"] ?? "587");
            _smtpUser = smtpSettings["User"] ?? throw new ArgumentNullException("SmtpSettings:User not configured");
            _smtpPassword = smtpSettings["Password"] ?? throw new ArgumentNullException("SmtpSettings:Password not configured");
            _fromEmail = smtpSettings["FromEmail"] ?? throw new ArgumentNullException("SmtpSettings:FromEmail not configured");
        }

        public async Task SendEmailConfirmationAsync(string toEmail, string confirmationLink, string userName)
        {
            var subject = "Confirmez votre adresse email - Ma Boutique";
            
            var htmlBody = $@"
                <!DOCTYPE html>
                <html>
                <head>
                    <style>
                        body {{ font-family: Arial, sans-serif; line-height: 1.6; color: #333; }}
                        .container {{ max-width: 600px; margin: 0 auto; padding: 20px; background-color: #f9f9f9; }}
                        .header {{ background: linear-gradient(135deg, #667eea 0%, #764ba2 100%); color: white; padding: 20px; text-align: center; border-radius: 5px 5px 0 0; }}
                        .content {{ background-color: white; padding: 20px; border-radius: 0 0 5px 5px; }}
                        .button {{ display: inline-block; background-color: #667eea; color: white; padding: 12px 30px; text-decoration: none; border-radius: 5px; margin: 20px 0; }}
                        .footer {{ text-align: center; margin-top: 20px; font-size: 12px; color: #666; }}
                    </style>
                </head>
                <body>
                    <div class=""container"">
                        <div class=""header"">
                            <h1>Confirmation d'Email</h1>
                        </div>
                        <div class=""content"">
                            <p>Bonjour <strong>{userName}</strong>,</p>
                            <p>Merci de votre inscription sur <strong>Ma Boutique</strong>!</p>
                            <p>Pour confirmer votre adresse email et activer votre compte, veuillez cliquer sur le bouton ci-dessous:</p>
                            <a href=""{confirmationLink}"" class=""button"">Confirmer mon Email</a>
                            <p>Ou copiez-collez ce lien dans votre navigateur:</p>
                            <p><small>{confirmationLink}</small></p>
                            <p><strong>Important:</strong> Ce lien expire dans 24 heures.</p>
                            <p>Si vous n'avez pas créé ce compte, veuillez ignorer cet email.</p>
                        </div>
                        <div class=""footer"">
                            <p>&copy; {DateTime.Now.Year} Ma Boutique - Tous droits réservés</p>
                        </div>
                    </div>
                </body>
                </html>
            ";

            using (var client = new SmtpClient(_smtpHost, _smtpPort))
            {
                client.EnableSsl = true;
                client.Credentials = new NetworkCredential(_smtpUser, _smtpPassword);

                var mailMessage = new MailMessage
                {
                    From = new MailAddress(_fromEmail, "Ma Boutique"),
                    Subject = subject,
                    Body = htmlBody,
                    IsBodyHtml = true
                };

                mailMessage.To.Add(toEmail);

                try
                {
                    await client.SendMailAsync(mailMessage);
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException($"Erreur lors de l'envoi de l'email: {ex.Message}", ex);
                }
                finally
                {
                    mailMessage.Dispose();
                }
            }
        }
    }
}
