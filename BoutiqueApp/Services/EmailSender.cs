using System.Net;
using System.Net.Mail;

namespace BoutiqueApp.Services
{
    public class EmailSender
    {
        private readonly string _smtpHost;
        private readonly int _smtpPort;
        private readonly bool _useLocalSmtp;
        private readonly NetworkCredential? _smtpCredentials;
        private readonly string _fromEmail;

        public EmailSender(IConfiguration configuration, IHostEnvironment environment)
        {
            var smtpSettings = configuration.GetSection("SmtpSettings");
            _smtpHost = smtpSettings["Host"] ?? throw new ArgumentNullException("SmtpSettings:Host not configured");
            _smtpPort = int.Parse(smtpSettings["Port"] ?? "587");
            _useLocalSmtp = environment.IsDevelopment()
                && smtpSettings.GetValue<bool>("UseLocalSmtp")
                && IPAddress.TryParse(_smtpHost, out var address)
                && IPAddress.IsLoopback(address);
            if (!_useLocalSmtp)
            {
                _smtpCredentials = new NetworkCredential(
                    smtpSettings["User"] ?? throw new ArgumentNullException("SmtpSettings:User not configured"),
                    smtpSettings["Password"] ?? throw new ArgumentNullException("SmtpSettings:Password not configured"));
            }
            _fromEmail = smtpSettings["FromEmail"] ?? throw new ArgumentNullException("SmtpSettings:FromEmail not configured");
        }

        public async Task SendEmailConfirmationAsync(string toEmail, string confirmationLink, string userName)
        {
            var subject = "Confirmez votre adresse email - Maison Cuir";
            var htmlBody = $@"
                <!DOCTYPE html>
                <html>
                <head>
                    <style>
                        body {{ font-family: Arial, sans-serif; line-height: 1.6; color: #3e342c; background: #f5f1ea; }}
                        .container {{ max-width: 600px; margin: 0 auto; padding: 24px; }}
                        .card {{ background: #ffffff; border: 1px solid #e0d6c8; border-radius: 16px; overflow: hidden; box-shadow: 0 4px 12px rgba(0,0,0,0.05); }}
                        .header {{ background: linear-gradient(90deg, #8b6b4c, #6b4a2f); color: white; padding: 22px; text-align: center; }}
                        .content {{ padding: 24px; }}
                        .button {{ display: inline-block; background-color: #6b4a2f; color: white !important; padding: 12px 28px; text-decoration: none; border-radius: 999px; margin: 20px 0; font-weight: 700; }}
                        .muted {{ color: #7a6a5f; font-size: 13px; }}
                        .footer {{ text-align: center; margin-top: 18px; font-size: 12px; color: #7a6a5f; }}
                    </style>
                </head>
                <body>
                    <div class=""container"">
                        <div class=""card"">
                            <div class=""header"">
                                <h1>Confirmation d'Email</h1>
                            </div>
                            <div class=""content"">
                                <p>Bonjour <strong>{userName}</strong>,</p>
                                <p>Merci de votre inscription sur <strong>Maison Cuir</strong>.</p>
                                <p>Pour confirmer votre adresse email et activer votre compte, veuillez cliquer sur le bouton ci-dessous :</p>
                                <a href=""{confirmationLink}"" class=""button"">Confirmer mon Email</a>
                                <p>Ou copiez-collez ce lien dans votre navigateur :</p>
                                <p class=""muted"">{confirmationLink}</p>
                                <p><strong>Important :</strong> Ce lien expire dans 24 heures.</p>
                                <p>Si vous n'avez pas cree ce compte, veuillez ignorer cet email.</p>
                            </div>
                        </div>
                        <div class=""footer"">
                            <p>&copy; {DateTime.Now.Year} Maison Cuir - Tous droits reserves</p>
                        </div>
                    </div>
                </body>
                </html>
            ";

            await SendHtmlEmailAsync(toEmail, subject, htmlBody);
        }

        public async Task SendEmailVerificationCodeAsync(string toEmail, string verificationCode, string userName)
        {
            var subject = "Votre code de verification - Maison Cuir";
            var htmlBody = $@"
                <!DOCTYPE html>
                <html>
                <head>
                    <style>
                        body {{ font-family: Arial, sans-serif; line-height: 1.6; color: #3e342c; background: #f5f1ea; }}
                        .container {{ max-width: 600px; margin: 0 auto; padding: 24px; }}
                        .card {{ background: #ffffff; border: 1px solid #e0d6c8; border-radius: 16px; overflow: hidden; box-shadow: 0 4px 12px rgba(0,0,0,0.05); }}
                        .header {{ background: linear-gradient(90deg, #f5f1ea, #efe6dc); border-bottom: 1px solid #e0d6c8; padding: 22px; text-align: center; color: #6b4a2f; }}
                        .content {{ padding: 24px; }}
                        .code {{ margin: 22px 0; text-align: center; font-size: 32px; letter-spacing: 10px; font-weight: 800; color: #6b4a2f; }}
                        .panel {{ background: #f8f3eb; border: 1px solid #e0d6c8; border-radius: 14px; padding: 16px; }}
                        .muted {{ color: #7a6a5f; font-size: 13px; }}
                        .footer {{ text-align: center; margin-top: 18px; font-size: 12px; color: #7a6a5f; }}
                    </style>
                </head>
                <body>
                    <div class=""container"">
                        <div class=""card"">
                            <div class=""header"">
                                <h1>Verification de votre email</h1>
                            </div>
                            <div class=""content"">
                                <p>Bonjour <strong>{userName}</strong>,</p>
                                <p>Voici votre code de verification Maison Cuir :</p>
                                <div class=""panel"">
                                    <div class=""code"">{verificationCode}</div>
                                </div>
                                <p>Entrez ce code sur la page de verification pour finaliser votre inscription.</p>
                                <p><strong>Ce code expire dans 10 minutes.</strong></p>
                                <p class=""muted"">Si vous n'etes pas a l'origine de cette demande, vous pouvez ignorer cet email.</p>
                            </div>
                        </div>
                        <div class=""footer"">
                            <p>&copy; {DateTime.Now.Year} Maison Cuir - Tous droits reserves</p>
                        </div>
                    </div>
                </body>
                </html>
            ";

            await SendHtmlEmailAsync(toEmail, subject, htmlBody);
        }

        public async Task SendPasswordResetCodeAsync(string toEmail, string resetCode, string userName)
        {
            var subject = "Votre code de reinitialisation - Maison Cuir";
            var htmlBody = $@"
                <!DOCTYPE html>
                <html>
                <head>
                    <style>
                        body {{ font-family: Arial, sans-serif; line-height: 1.6; color: #3e342c; background: #f5f1ea; }}
                        .container {{ max-width: 600px; margin: 0 auto; padding: 24px; }}
                        .card {{ background: #ffffff; border: 1px solid #e0d6c8; border-radius: 16px; overflow: hidden; box-shadow: 0 4px 12px rgba(0,0,0,0.05); }}
                        .header {{ background: linear-gradient(90deg, #f5f1ea, #efe6dc); border-bottom: 1px solid #e0d6c8; padding: 22px; text-align: center; color: #6b4a2f; }}
                        .content {{ padding: 24px; }}
                        .code {{ margin: 22px 0; text-align: center; font-size: 32px; letter-spacing: 10px; font-weight: 800; color: #6b4a2f; }}
                        .panel {{ background: #f8f3eb; border: 1px solid #e0d6c8; border-radius: 14px; padding: 16px; }}
                        .muted {{ color: #7a6a5f; font-size: 13px; }}
                        .footer {{ text-align: center; margin-top: 18px; font-size: 12px; color: #7a6a5f; }}
                    </style>
                </head>
                <body>
                    <div class=""container"">
                        <div class=""card"">
                            <div class=""header"">
                                <h1>Reinitialisation de votre mot de passe</h1>
                            </div>
                            <div class=""content"">
                                <p>Bonjour <strong>{userName}</strong>,</p>
                                <p>Voici votre code de reinitialisation Maison Cuir :</p>
                                <div class=""panel"">
                                    <div class=""code"">{resetCode}</div>
                                </div>
                                <p>Entrez ce code sur la page de reinitialisation pour definir un nouveau mot de passe.</p>
                                <p><strong>Ce code expire dans 10 minutes.</strong></p>
                                <p class=""muted"">Si vous n'etes pas a l'origine de cette demande, vous pouvez ignorer cet email.</p>
                            </div>
                        </div>
                        <div class=""footer"">
                            <p>&copy; {DateTime.Now.Year} Maison Cuir - Tous droits reserves</p>
                        </div>
                    </div>
                </body>
                </html>
            ";

            await SendHtmlEmailAsync(toEmail, subject, htmlBody);
        }

        public async Task SendPendingEmailChangeCodeAsync(string toEmail, string verificationCode, string userName)
        {
            var subject = "Verification de votre nouvelle adresse email - Maison Cuir";
            var htmlBody = $@"
                <!DOCTYPE html>
                <html>
                <head>
                    <style>
                        body {{ font-family: Arial, sans-serif; line-height: 1.6; color: #3e342c; background: #f5f1ea; }}
                        .container {{ max-width: 600px; margin: 0 auto; padding: 24px; }}
                        .card {{ background: #ffffff; border: 1px solid #e0d6c8; border-radius: 16px; overflow: hidden; box-shadow: 0 4px 12px rgba(0,0,0,0.05); }}
                        .header {{ background: linear-gradient(90deg, #f5f1ea, #efe6dc); border-bottom: 1px solid #e0d6c8; padding: 22px; text-align: center; color: #6b4a2f; }}
                        .content {{ padding: 24px; }}
                        .code {{ margin: 22px 0; text-align: center; font-size: 32px; letter-spacing: 10px; font-weight: 800; color: #6b4a2f; }}
                        .panel {{ background: #f8f3eb; border: 1px solid #e0d6c8; border-radius: 14px; padding: 16px; }}
                        .muted {{ color: #7a6a5f; font-size: 13px; }}
                        .footer {{ text-align: center; margin-top: 18px; font-size: 12px; color: #7a6a5f; }}
                    </style>
                </head>
                <body>
                    <div class=""container"">
                        <div class=""card"">
                            <div class=""header"">
                                <h1>Verification de votre nouvelle adresse email</h1>
                            </div>
                            <div class=""content"">
                                <p>Bonjour <strong>{userName}</strong>,</p>
                                <p>Vous avez demande la modification de votre adresse email sur <strong>Maison Cuir</strong>.</p>
                                <p>Voici le code a 6 chiffres a saisir pour confirmer cette nouvelle adresse :</p>
                                <div class=""panel"">
                                    <div class=""code"">{verificationCode}</div>
                                </div>
                                <p><strong>Ce code expire dans 10 minutes.</strong></p>
                                <p class=""muted"">Si vous n'etes pas a l'origine de cette demande, ignorez simplement cet email.</p>
                            </div>
                        </div>
                        <div class=""footer"">
                            <p>&copy; {DateTime.Now.Year} Maison Cuir - Tous droits reserves</p>
                        </div>
                    </div>
                </body>
                </html>
            ";

            await SendHtmlEmailAsync(toEmail, subject, htmlBody);
        }

        private async Task SendHtmlEmailAsync(string toEmail, string subject, string htmlBody)
        {
            using var client = new SmtpClient(_smtpHost, _smtpPort)
            {
                EnableSsl = !_useLocalSmtp,
                Credentials = _smtpCredentials
            };

            using var mailMessage = new MailMessage
            {
                From = new MailAddress(_fromEmail, "Maison Cuir"),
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
        }
    }
}
