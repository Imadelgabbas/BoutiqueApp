using Microsoft.AspNetCore.Mvc;
using BoutiqueApp.Models;
using BoutiqueApp.Services;
using BoutiqueApp.Services.Interfaces;
using BoutiqueApp.Utilities;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.RateLimiting;

namespace BoutiqueApp.Controllers
{
    public class UsersController : Controller
    {
        private readonly IUserService _userService;
        private readonly ILogService _logService;
        private readonly EmailSender _emailSender;
        private readonly ILogger<UsersController> _logger;
        private static readonly TimeSpan AuthenticationCookieLifetime = TimeSpan.FromDays(30);

        public UsersController(IUserService userService, ILogService logService, EmailSender emailSender, ILogger<UsersController> logger)
        {
            _userService = userService;
            _logService = logService;
            _emailSender = emailSender;
            _logger = logger;
        }

        // GET: Users (Admin only)
        public async Task<IActionResult> Index()
        {
            var actor = await GetCurrentAuthenticatedUserAsync();
            if (actor == null)
            {
                return RedirectToAction("Login");
            }

            if (!RolePermissions.CanAccessAdmin(actor.Role))
            {
                TempData["Error"] = "Vous n'avez pas l'autorisation d'acceder a la gestion des utilisateurs.";
                return RedirectToAction("Profile");
            }

            var users = await _userService.GetAllAsync();
            return View(users);
        }

        // GET: Users/Register
        public IActionResult Register()
        {
            _logger.LogInformation("Register GET action called");
            return View(new User());
        }

        // POST: Users/Register
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(User user)
        {
            _logger.LogInformation("Register POST action called for email: {Email}", 
                string.IsNullOrEmpty(user?.Email) ? "unknown" : user.Email);

            if (user == null)
            {
                return View(new User());
            }

            if (string.IsNullOrWhiteSpace(user.ConfirmMotDePasse))
            {
                ModelState.AddModelError(nameof(BoutiqueApp.Models.User.ConfirmMotDePasse), "Veuillez confirmer votre mot de passe.");
            }
            else if (!string.Equals(user.MotDePasse, user.ConfirmMotDePasse, StringComparison.Ordinal))
            {
                ModelState.AddModelError(nameof(BoutiqueApp.Models.User.ConfirmMotDePasse), "La confirmation du mot de passe ne correspond pas.");
            }
            
            if (!ModelState.IsValid)
            {
                return View(user);
            }

            user.Email = (user.Email ?? string.Empty).Trim();

            var existingUser = await _userService.GetByEmailCaseInsensitiveAsync(user.Email);
            if (existingUser != null)
            {
                if (existingUser.IsEmailVerified)
                {
                    ModelState.AddModelError("Email", "Cet email est deja utilise.");
                    return View(user);
                }

                var verificationCooldown = GetCodeCooldownRemainingSeconds(existingUser.EmailVerificationCodeCreatedAt);
                if (verificationCooldown > 0)
                {
                    TempData["Error"] = $"Veuillez attendre {verificationCooldown} seconde(s) avant de demander un nouveau code de verification.";
                    return RedirectToAction("VerifyEmailCode", new { email = existingUser.Email });
                }

                existingUser.Prenom = user.Prenom;
                existingUser.Nom = user.Nom;
                existingUser.Telephone = user.Telephone;
                if (!string.IsNullOrWhiteSpace(user.MotDePasse))
                {
                    existingUser.MotDePasse = user.MotDePasse;
                }

                var resendCode = TokenGenerator.GenerateSixDigitCode();
                SetEmailVerificationCode(existingUser, resendCode);
                await _userService.UpdateAsync(existingUser.Id!, existingUser);

                try
                {
                    await _emailSender.SendEmailVerificationCodeAsync(existingUser.Email, resendCode, $"{existingUser.Prenom} {existingUser.Nom}");
                    TempData["Success"] = "Un compte existe deja avec cet email mais n'est pas encore verifie. Un nouveau code vient d'etre envoye.";
                }
                catch
                {
                    TempData["Error"] = "Un compte existe deja avec cet email, mais l'envoi du code a echoue. Utilisez l'option de renvoi sur la page de verification.";
                }

                await _logService.CreateAsync(new Log
                {
                    Action = "Renvoi code verification inscription",
                    Description = $"Code de verification renvoye pour: {existingUser.Email}",
                    Entite = "User",
                    EntiteId = existingUser.Id,
                    UserName = existingUser.Email
                });

                return RedirectToAction("VerifyEmailCode", new { email = existingUser.Email });
            }

            user.Role = RolePermissions.UserRole;
            user.IsEmailVerified = false;
            user.EmailConfirmToken = null;
            user.EmailConfirmTokenExpiry = null;

            var verificationCode = TokenGenerator.GenerateSixDigitCode();
            SetEmailVerificationCode(user, verificationCode);

            await _userService.CreateAsync(user);

            try
            {
                await _emailSender.SendEmailVerificationCodeAsync(user.Email, verificationCode, $"{user.Prenom} {user.Nom}");
                TempData["Success"] = "Inscription reussie. Un code de verification a 6 chiffres a ete envoye a votre adresse email.";
            }
            catch
            {
                TempData["Error"] = "Votre compte a ete cree, mais l'envoi du code a echoue. Vous pouvez demander un nouveau code depuis la page de verification.";
            }

            await _logService.CreateAsync(new Log
            {
                Action = "Inscription",
                Description = $"Nouvel utilisateur inscrit: {user.Email}",
                Entite = "User",
                EntiteId = user.Id,
                UserName = user.Email
            });

            return RedirectToAction("VerifyEmailCode", new { email = user.Email });
        }

        // GET: Users/VerifyEmailCode
        public async Task<IActionResult> VerifyEmailCode(string email)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                return View(new EmailVerificationCodeViewModel());
            }

            var user = await _userService.GetByEmailCaseInsensitiveAsync(email.Trim());
            if (user == null)
            {
                TempData["Error"] = "Utilisateur non trouve.";
                return RedirectToAction("Register");
            }

            if (user.IsEmailVerified)
            {
                TempData["Success"] = "Votre email est deja verifie. Vous pouvez vous connecter.";
                return RedirectToAction("Login");
            }

            return View(BuildEmailVerificationViewModel(user));
        }

        // POST: Users/VerifyEmailCode
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> VerifyEmailCode(EmailVerificationCodeViewModel model)
        {
            model.Email = (model.Email ?? string.Empty).Trim();
            model.Code = (model.Code ?? string.Empty).Trim();

            var user = await _userService.GetByEmailCaseInsensitiveAsync(model.Email);
            if (user == null)
            {
                TempData["Error"] = "Utilisateur non trouve.";
                return RedirectToAction("Register");
            }

            model.MaskedEmail = MaskEmail(user.Email);
            model.ExpiresAt = user.EmailVerificationCodeExpiresAt;

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            if (user.IsEmailVerified)
            {
                TempData["Success"] = "Votre email est deja verifie. Vous pouvez vous connecter.";
                return RedirectToAction("Login");
            }

            if (string.IsNullOrEmpty(user.EmailVerificationCode) || user.EmailVerificationCodeExpiresAt == null)
            {
                ModelState.AddModelError("", "Aucun code actif n'a ete trouve. Veuillez demander un nouveau code.");
                return View(model);
            }

            if (user.EmailVerificationCodeExpiresAt < DateTime.UtcNow)
            {
                ModelState.AddModelError("Code", "Le code a expire. Demandez-en un nouveau.");
                return View(model);
            }

            if (!BCrypt.Net.BCrypt.Verify(model.Code, user.EmailVerificationCode))
            {
                ModelState.AddModelError("Code", "Le code de verification est incorrect.");
                return View(model);
            }

            user.IsEmailVerified = true;
            user.EmailVerificationCode = null;
            user.EmailVerificationCodeCreatedAt = null;
            user.EmailVerificationCodeExpiresAt = null;
            user.EmailConfirmToken = null;
            user.EmailConfirmTokenExpiry = null;

            await _userService.UpdateAsync(user.Id!, user);

            await _logService.CreateAsync(new Log
            {
                Action = "Verification email par code",
                Description = $"Email verifie via code: {user.Email}",
                Entite = "User",
                EntiteId = user.Id,
                UserName = user.Email
            });

            TempData["Success"] = "Votre email a ete verifie avec succes. Vous pouvez maintenant vous connecter.";
            return RedirectToAction("Login");
        }

        // POST: Users/ResendVerificationCode
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResendVerificationCode(string email)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                TempData["Error"] = "Adresse email manquante pour renvoyer le code.";
                return RedirectToAction("Register");
            }

            var user = await _userService.GetByEmailCaseInsensitiveAsync(email.Trim());
            if (user == null)
            {
                TempData["Error"] = "Utilisateur non trouve.";
                return RedirectToAction("Register");
            }

            if (user.IsEmailVerified)
            {
                TempData["Success"] = "Votre email est deja verifie. Vous pouvez vous connecter.";
                return RedirectToAction("Login");
            }

            var verificationCooldown = GetCodeCooldownRemainingSeconds(user.EmailVerificationCodeCreatedAt);
            if (verificationCooldown > 0)
            {
                TempData["Error"] = $"Veuillez attendre {verificationCooldown} seconde(s) avant de renvoyer un nouveau code.";
                return RedirectToAction("VerifyEmailCode", new { email = user.Email });
            }

            var code = TokenGenerator.GenerateSixDigitCode();
            SetEmailVerificationCode(user, code);
            await _userService.UpdateAsync(user.Id!, user);

            try
            {
                await _emailSender.SendEmailVerificationCodeAsync(user.Email, code, $"{user.Prenom} {user.Nom}");
                TempData["Success"] = "Un nouveau code de verification a ete envoye.";
            }
            catch
            {
                TempData["Error"] = "Le renvoi du code a echoue. Veuillez reessayer dans un instant.";
            }

            await _logService.CreateAsync(new Log
            {
                Action = "Renvoi code verification",
                Description = $"Code de verification renvoye: {user.Email}",
                Entite = "User",
                EntiteId = user.Id,
                UserName = user.Email
            });

            return RedirectToAction("VerifyEmailCode", new { email = user.Email });
        }

        // GET: Users/VerifyNewEmail
        public async Task<IActionResult> VerifyNewEmail()
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login");
            }

            var user = await _userService.GetByIdAsync(userId);
            if (user == null)
            {
                return NotFound();
            }

            if (string.IsNullOrWhiteSpace(user.PendingEmail))
            {
                TempData["Error"] = "Aucune nouvelle adresse email n'est en attente de verification.";
                return RedirectToAction("Profile");
            }

            return View(BuildVerifyNewEmailViewModel(user));
        }

        // POST: Users/VerifyNewEmail
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> VerifyNewEmail(VerifyNewEmailViewModel model)
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login");
            }

            model.Code = (model.Code ?? string.Empty).Trim();

            var user = await _userService.GetByIdAsync(userId);
            if (user == null)
            {
                return NotFound();
            }

            if (string.IsNullOrWhiteSpace(user.PendingEmail))
            {
                TempData["Error"] = "Aucune nouvelle adresse email n'est en attente de verification.";
                return RedirectToAction("Profile");
            }

            model.CurrentEmail = user.Email;
            model.PendingEmail = user.PendingEmail;
            model.MaskedPendingEmail = MaskEmail(user.PendingEmail);
            model.ExpiresAt = user.PendingEmailVerificationCodeExpiresAt;

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var duplicateUser = await _userService.GetByEmailCaseInsensitiveAsync(user.PendingEmail);
            if (duplicateUser != null && duplicateUser.Id != userId)
            {
                ClearPendingEmailChangeVerification(user);
                await _userService.UpdateAsync(userId, user);

                TempData["Error"] = "Cette adresse email est deja utilisee par un autre compte. Veuillez en choisir une autre.";
                return RedirectToAction("Profile");
            }

            if (string.IsNullOrEmpty(user.PendingEmailVerificationCode) || user.PendingEmailVerificationCodeExpiresAt == null)
            {
                ModelState.AddModelError("", "Aucun code actif n'a ete trouve. Veuillez demander un nouveau code.");
                return View(model);
            }

            if (user.PendingEmailVerificationCodeExpiresAt < DateTime.UtcNow)
            {
                ModelState.AddModelError("Code", "Le code a expire. Veuillez demander un nouveau code.");
                return View(model);
            }

            if (!BCrypt.Net.BCrypt.Verify(model.Code, user.PendingEmailVerificationCode))
            {
                ModelState.AddModelError("Code", "Le code de verification est incorrect.");
                return View(model);
            }

            var previousEmail = user.Email;
            user.Email = user.PendingEmail;
            ClearPendingEmailChangeVerification(user);

            await _userService.UpdateAsync(userId, user);

            HttpContext.Session.SetString("UserEmail", user.Email);
            HttpContext.Session.SetString("UserName", $"{user.Prenom} {user.Nom}");

            await _logService.CreateAsync(new Log
            {
                UserId = userId,
                UserName = user.Email,
                Action = "Verification nouvelle adresse email",
                Description = $"Adresse email modifiee de {previousEmail} vers {user.Email}",
                Entite = "User",
                EntiteId = userId
            });

            TempData["Success"] = "Votre nouvelle adresse email a ete verifiee avec succes.";
            return RedirectToAction("Profile");
        }

        // POST: Users/ResendPendingEmailChangeCode
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResendPendingEmailChangeCode()
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login");
            }

            var user = await _userService.GetByIdAsync(userId);
            if (user == null)
            {
                return NotFound();
            }

            if (string.IsNullOrWhiteSpace(user.PendingEmail))
            {
                TempData["Error"] = "Aucune nouvelle adresse email n'est en attente de verification.";
                return RedirectToAction("Profile");
            }

            var cooldown = GetCodeCooldownRemainingSeconds(user.PendingEmailVerificationCodeCreatedAt);
            if (cooldown > 0)
            {
                TempData["Error"] = $"Veuillez attendre {cooldown} seconde(s) avant de renvoyer un nouveau code.";
                return RedirectToAction("VerifyNewEmail");
            }

            var duplicateUser = await _userService.GetByEmailCaseInsensitiveAsync(user.PendingEmail);
            if (duplicateUser != null && duplicateUser.Id != userId)
            {
                ClearPendingEmailChangeVerification(user);
                await _userService.UpdateAsync(userId, user);

                TempData["Error"] = "Cette adresse email est deja utilisee par un autre compte. Veuillez en choisir une autre.";
                return RedirectToAction("Profile");
            }

            var code = TokenGenerator.GenerateSixDigitCode();
            SetPendingEmailChangeVerification(user, user.PendingEmail, code);
            await _userService.UpdateAsync(userId, user);

            try
            {
                await _emailSender.SendPendingEmailChangeCodeAsync(user.PendingEmail, code, $"{user.Prenom} {user.Nom}");
                TempData["Success"] = "Un nouveau code de verification a ete envoye a votre nouvelle adresse email.";
            }
            catch
            {
                TempData["Error"] = "Le renvoi du code a echoue. Veuillez reessayer dans un instant.";
            }

            await _logService.CreateAsync(new Log
            {
                UserId = userId,
                UserName = user.Email,
                Action = "Renvoi code verification nouvelle adresse email",
                Description = $"Code de verification renvoye pour la nouvelle adresse: {user.PendingEmail}",
                Entite = "User",
                EntiteId = userId
            });

            return RedirectToAction("VerifyNewEmail");
        }

        // GET: Users/ConfirmEmail
        public async Task<IActionResult> ConfirmEmail(string email, string token)
        {
            if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(token))
            {
                TempData["Error"] = "Lien de confirmation invalide.";
                return RedirectToAction("Login");
            }

            var user = await _userService.GetByEmailCaseInsensitiveAsync(email);
            if (user == null)
            {
                TempData["Error"] = "Utilisateur non trouve.";
                return RedirectToAction("Login");
            }

            if (user.IsEmailVerified)
            {
                TempData["Success"] = "Votre email a deja ete confirme.";
                return RedirectToAction("Login");
            }

            if (user.EmailConfirmToken != token)
            {
                TempData["Error"] = "Lien de confirmation invalide.";
                return RedirectToAction("Login");
            }

            if (user.EmailConfirmTokenExpiry < DateTime.Now)
            {
                TempData["Error"] = "Le lien de confirmation a expire. Veuillez vous reinscrire.";
                return RedirectToAction("Register");
            }

            user.IsEmailVerified = true;
            user.EmailConfirmToken = null;
            user.EmailConfirmTokenExpiry = null;
            user.EmailVerificationCode = null;
            user.EmailVerificationCodeCreatedAt = null;
            user.EmailVerificationCodeExpiresAt = null;

            await _userService.UpdateAsync(user.Id!, user);

            await _logService.CreateAsync(new Log
            {
                Action = "Confirmation email",
                Description = $"Email confirme: {user.Email}",
                Entite = "User",
                EntiteId = user.Id,
                UserName = user.Email
            });

            TempData["Success"] = "Votre email a ete confirme avec succes. Vous pouvez maintenant vous connecter.";
            return RedirectToAction("Login");
        }

        // GET: Users/Login
        public IActionResult Login()
        {
            _logger.LogInformation("Login GET action called");

            var loginRateLimitError = HttpContext.Session.GetString("LoginRateLimitError");
            if (!string.IsNullOrWhiteSpace(loginRateLimitError))
            {
                TempData["Error"] = loginRateLimitError;
                HttpContext.Session.Remove("LoginRateLimitError");
            }

            return View();
        }

        // GET: Users/ForgotPassword
        public IActionResult ForgotPassword()
        {
            return View(new ForgotPasswordViewModel());
        }

        // POST: Users/ForgotPassword
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
        {
            model.Email = (model.Email ?? string.Empty).Trim();

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var user = await _userService.GetByEmailCaseInsensitiveAsync(model.Email);
            if (user == null)
            {
                ModelState.AddModelError("Email", "Aucun compte n'est associe a cette adresse email.");
                return View(model);
            }

            var resetCooldown = GetCodeCooldownRemainingSeconds(user.PasswordResetCodeCreatedAt);
            if (resetCooldown > 0)
            {
                TempData["Error"] = $"Veuillez attendre {resetCooldown} seconde(s) avant de demander un nouveau code de reinitialisation.";
                return RedirectToAction("ResetPassword", new { email = user.Email });
            }

            var resetCode = TokenGenerator.GenerateSixDigitCode();
            SetPasswordResetCode(user, resetCode);
            await _userService.UpdateAsync(user.Id!, user);

            try
            {
                await _emailSender.SendPasswordResetCodeAsync(user.Email, resetCode, $"{user.Prenom} {user.Nom}");
            }
            catch
            {
                TempData["Error"] = "L'envoi du code de reinitialisation a echoue. Veuillez reessayer dans un instant.";
                return View(model);
            }

            await _logService.CreateAsync(new Log
            {
                Action = "Demande reinitialisation mot de passe",
                Description = $"Code de reinitialisation envoye: {user.Email}",
                Entite = "User",
                EntiteId = user.Id,
                UserName = user.Email
            });

            TempData["Success"] = "Un code de reinitialisation a ete envoye a votre adresse email.";
            return RedirectToAction("ResetPassword", new { email = user.Email });
        }

        // GET: Users/ResetPassword
        public async Task<IActionResult> ResetPassword(string email)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                return View(new ResetPasswordViewModel());
            }

            var user = await _userService.GetByEmailCaseInsensitiveAsync(email.Trim());
            if (user == null)
            {
                TempData["Error"] = "Utilisateur non trouve.";
                return RedirectToAction("ForgotPassword");
            }

            return View(BuildResetPasswordViewModel(user));
        }

        // POST: Users/ResetPassword
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
        {
            model.Email = (model.Email ?? string.Empty).Trim();
            model.Code = (model.Code ?? string.Empty).Trim();

            var user = await _userService.GetByEmailCaseInsensitiveAsync(model.Email);
            if (user == null)
            {
                TempData["Error"] = "Utilisateur non trouve.";
                return RedirectToAction("ForgotPassword");
            }

            model.MaskedEmail = MaskEmail(user.Email);
            model.ExpiresAt = user.PasswordResetCodeExpiresAt;

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            if (string.IsNullOrEmpty(user.PasswordResetCode) || user.PasswordResetCodeExpiresAt == null)
            {
                ModelState.AddModelError("", "Aucun code actif n'a ete trouve. Veuillez demander un nouveau code.");
                return View(model);
            }

            if (user.PasswordResetCodeExpiresAt < DateTime.UtcNow)
            {
                ModelState.AddModelError("Code", "Le code a expire. Veuillez demander un nouveau code.");
                return View(model);
            }

            if (!BCrypt.Net.BCrypt.Verify(model.Code, user.PasswordResetCode))
            {
                ModelState.AddModelError("Code", "Le code de reinitialisation est incorrect.");
                return View(model);
            }

            user.MotDePasse = model.NewPassword;
            user.PasswordResetCode = null;
            user.PasswordResetCodeCreatedAt = null;
            user.PasswordResetCodeExpiresAt = null;
            user.FailedLoginAttempts = 0;
            user.LockoutEndUtc = null;

            await _userService.UpdateAsync(user.Id!, user);

            await _logService.CreateAsync(new Log
            {
                Action = "Reinitialisation mot de passe",
                Description = $"Mot de passe reinitialise: {user.Email}",
                Entite = "User",
                EntiteId = user.Id,
                UserName = user.Email
            });

            TempData["Success"] = "Votre mot de passe a ete reinitialise avec succes. Vous pouvez maintenant vous connecter.";
            return RedirectToAction("Login");
        }

        // POST: Users/Login
        [HttpPost]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("LoginPost")]
        public async Task<IActionResult> Login(string email, string password)
        {
            _logger.LogInformation("Login POST action called for email: {Email}", email ?? "unknown");

            email = (email ?? string.Empty).Trim();
            var (user, reason) = await _userService.AuthenticateAsyncWithReason(email, password);

            if (user != null)
            {
                var normalizedRole = RolePermissions.NormalizeRoleForStorage(user.Role);
                await SignInUserAsync(user, normalizedRole);

                HttpContext.Session.SetString("UserId", user.Id!);
                HttpContext.Session.SetString("UserName", $"{user.Prenom} {user.Nom}");
                HttpContext.Session.SetString("UserEmail", user.Email);
                HttpContext.Session.SetString("UserRole", normalizedRole);

                await _logService.CreateAsync(new Log
                {
                    UserId = user.Id,
                    UserName = user.Email,
                    Action = "Connexion",
                    Description = "Connexion reussie",
                    Entite = "User",
                    EntiteId = user.Id,
                    AdresseIP = HttpContext.Connection.RemoteIpAddress?.ToString()
                });

                if (RolePermissions.IsAdmin(normalizedRole) || RolePermissions.IsSuperAdmin(normalizedRole))
                {
                    return RedirectToAction("Index", "Admin");
                }

                if (RolePermissions.IsLivreur(normalizedRole))
                {
                    return Redirect("/Livreur");
                }

                return RedirectToAction("Index", "Produits");
            }

            if (reason == "account_inactive")
            {
                ModelState.AddModelError("", "Votre compte est inactif. Veuillez contacter le support.");
            }
            else if (reason == "account_locked")
            {
                ModelState.AddModelError("", "Trop de tentatives. Réessayez dans 15 minutes.");
            }
            else if (reason == "email_not_verified")
            {
                TempData["Error"] = "Veuillez verifier votre adresse email avant de vous connecter.";
                return RedirectToAction("VerifyEmailCode", new { email = email });
            }
            else
            {
                ModelState.AddModelError("", "Email ou mot de passe incorrect.");
            }

            return View();
        }

        // GET: Users/Logout
        public async Task<IActionResult> Logout()
        {
            var userId = HttpContext.Session.GetString("UserId");
            var userEmail = HttpContext.Session.GetString("UserEmail");

            if (!string.IsNullOrEmpty(userId))
            {
                await _logService.CreateAsync(new Log
                {
                    UserId = userId,
                    UserName = userEmail,
                    Action = "Deconnexion",
                    Description = "Deconnexion reussie",
                    Entite = "User",
                    EntiteId = userId
                });
            }

            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            HttpContext.Session.Clear();
            return RedirectToAction("Index", "Home");
        }

        // GET: Users/Profile
        public async Task<IActionResult> Profile()
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login");
            }

            var user = await _userService.GetByIdAsync(userId);
            if (user == null)
            {
                return NotFound();
            }

            return View(user);
        }

        // POST: Users/UpdateProfile
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateProfile(User user)
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login");
            }

            user.Email = (user.Email ?? string.Empty).Trim();
            ModelState.Remove("MotDePasse");

            if (ModelState.IsValid)
            {
                var existingUser = await _userService.GetByIdAsync(userId);
                if (existingUser == null)
                {
                    return NotFound();
                }

                var emailChanged = !string.Equals(existingUser.Email, user.Email, StringComparison.OrdinalIgnoreCase);

                if (emailChanged)
                {
                    if (string.IsNullOrWhiteSpace(user.Email) || !new EmailAddressAttribute().IsValid(user.Email))
                    {
                        TempData["Error"] = "Veuillez saisir une adresse email valide.";
                        return RedirectToAction("Profile");
                    }

                    var emailExists = await _userService.GetByEmailCaseInsensitiveAsync(user.Email);
                    if (emailExists != null && emailExists.Id != userId)
                    {
                        TempData["Error"] = "Cet email est deja utilise par un autre utilisateur.";
                        return RedirectToAction("Profile");
                    }
                }

                existingUser.Nom = user.Nom;
                existingUser.Prenom = user.Prenom;
                existingUser.Telephone = user.Telephone;
                existingUser.Adresse = user.Adresse;
                existingUser.Ville = user.Ville;
                existingUser.CodePostal = user.CodePostal;
                existingUser.Pays = user.Pays;
                existingUser.MotDePasse = existingUser.MotDePasse;

                if (!emailChanged)
                {
                    existingUser.Email = user.Email;
                }

                await _userService.UpdateAsync(userId, existingUser);
                HttpContext.Session.SetString("UserName", $"{user.Prenom} {user.Nom}");
                HttpContext.Session.SetString("UserEmail", existingUser.Email);

                await _logService.CreateAsync(new Log
                {
                    UserId = userId,
                    UserName = existingUser.Email,
                    Action = "Modification profil",
                    Description = emailChanged
                        ? $"Profil utilisateur modifie avec demande de changement d'email vers {user.Email}"
                        : "Profil utilisateur modifie",
                    Entite = "User",
                    EntiteId = userId
                });

                if (emailChanged)
                {
                    var samePendingEmail = string.Equals(existingUser.PendingEmail, user.Email, StringComparison.OrdinalIgnoreCase);
                    var pendingCooldown = samePendingEmail
                        ? GetCodeCooldownRemainingSeconds(existingUser.PendingEmailVerificationCodeCreatedAt)
                        : 0;

                    if (samePendingEmail && pendingCooldown > 0)
                    {
                        TempData["Success"] = $"Profil mis a jour. La verification de votre nouvelle adresse email est deja en cours. Vous pourrez demander un nouveau code dans {pendingCooldown} seconde(s).";
                        return RedirectToAction("VerifyNewEmail");
                    }

                    var verificationCode = TokenGenerator.GenerateSixDigitCode();
                    SetPendingEmailChangeVerification(existingUser, user.Email, verificationCode);
                    await _userService.UpdateAsync(userId, existingUser);

                    try
                    {
                        await _emailSender.SendPendingEmailChangeCodeAsync(user.Email, verificationCode, $"{existingUser.Prenom} {existingUser.Nom}");
                        TempData["Success"] = "Profil mis a jour. Verifiez maintenant votre nouvelle adresse email avec le code envoye.";
                    }
                    catch
                    {
                        TempData["Error"] = "Votre profil a ete mis a jour, mais l'envoi du code de verification a echoue. Vous pouvez renvoyer le code depuis la page de verification.";
                    }

                    await _logService.CreateAsync(new Log
                    {
                        UserId = userId,
                        UserName = existingUser.Email,
                        Action = "Demande changement email",
                        Description = $"Nouvelle adresse email en attente de verification: {user.Email}",
                        Entite = "User",
                        EntiteId = userId
                    });

                    return RedirectToAction("VerifyNewEmail");
                }

                TempData["Success"] = "Profil mis a jour avec succes.";
                return RedirectToAction("Profile");
            }

            return View("Profile", user);
        }

        // POST: Users/ChangePassword
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(string currentPassword, string newPassword, string confirmPassword)
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login");
            }

            if (string.IsNullOrWhiteSpace(currentPassword) || string.IsNullOrWhiteSpace(newPassword) || string.IsNullOrWhiteSpace(confirmPassword))
            {
                TempData["Error"] = "Veuillez remplir tous les champs du formulaire de changement de mot de passe.";
                TempData["OpenPasswordPanel"] = "true";
                return RedirectToAction("Profile");
            }

            if (newPassword != confirmPassword)
            {
                TempData["Error"] = "La confirmation du nouveau mot de passe ne correspond pas.";
                TempData["OpenPasswordPanel"] = "true";
                return RedirectToAction("Profile");
            }

            if (!SecurityRules.IsStrongPassword(newPassword))
            {
                TempData["Error"] = SecurityRules.StrongPasswordErrorMessage;
                TempData["OpenPasswordPanel"] = "true";
                return RedirectToAction("Profile");
            }

            var existingUser = await _userService.GetByIdAsync(userId);
            if (existingUser == null)
            {
                return NotFound();
            }

            if (!BCrypt.Net.BCrypt.Verify(currentPassword, existingUser.MotDePasse))
            {
                TempData["Error"] = "Le mot de passe actuel est incorrect.";
                TempData["OpenPasswordPanel"] = "true";
                return RedirectToAction("Profile");
            }

            existingUser.MotDePasse = newPassword;
            existingUser.PasswordResetCode = null;
            existingUser.PasswordResetCodeCreatedAt = null;
            existingUser.PasswordResetCodeExpiresAt = null;
            existingUser.FailedLoginAttempts = 0;
            existingUser.LockoutEndUtc = null;

            await _userService.UpdateAsync(userId, existingUser);

            await _logService.CreateAsync(new Log
            {
                UserId = userId,
                UserName = existingUser.Email,
                Action = "Changement mot de passe",
                Description = "Mot de passe modifie depuis le profil utilisateur",
                Entite = "User",
                EntiteId = userId
            });

            TempData["Success"] = "Votre mot de passe a ete mis a jour avec succes.";
            return RedirectToAction("Profile");
        }

        // POST: Users/Profile (legacy)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Profile(User user)
        {
            return await UpdateProfile(user);
        }

        // GET: Users/Edit/5 (Admin only)
        public async Task<IActionResult> Edit(string id)
        {
            var actor = await GetCurrentAuthenticatedUserAsync();
            if (actor == null)
            {
                return RedirectToAction("Login");
            }

            var user = await _userService.GetByIdAsync(id);
            if (user == null)
            {
                return NotFound();
            }

            if (string.Equals(actor.Id, user.Id, StringComparison.Ordinal))
            {
                TempData["Error"] = "Utilisez votre profil pour modifier votre propre compte.";
                return RedirectToAction("Profile");
            }

            if (!RolePermissions.CanEditManagedUser(actor.Role, actor.Id, user))
            {
                TempData["Error"] = "Vous n'avez pas l'autorisation de modifier cet utilisateur.";
                return RedirectToAction("Index");
            }

            PopulateUserEditViewData(actor, user, await GetSuperAdminCountAsync());
            return View(user);
        }

        // POST: Users/Edit/5 (Admin only)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, User user)
        {
            var actor = await GetCurrentAuthenticatedUserAsync();
            if (actor == null)
            {
                return RedirectToAction("Login");
            }

            user.Email = (user.Email ?? string.Empty).Trim();
            ModelState.Remove("MotDePasse");

            var existingUser = await _userService.GetByIdAsync(id);
            if (existingUser == null)
            {
                return NotFound();
            }

            if (string.Equals(actor.Id, existingUser.Id, StringComparison.Ordinal))
            {
                TempData["Error"] = "Utilisez votre profil pour modifier votre propre compte.";
                return RedirectToAction("Profile");
            }

            if (!RolePermissions.CanEditManagedUser(actor.Role, actor.Id, existingUser))
            {
                TempData["Error"] = "Vous n'avez pas l'autorisation de modifier cet utilisateur.";
                return RedirectToAction("Index");
            }

            PopulateUserEditViewData(actor, existingUser, await GetSuperAdminCountAsync());

            if (!ModelState.IsValid)
            {
                user.Role = existingUser.Role;
                user.Actif = existingUser.Actif;
                return View(user);
            }

            var emailExists = await _userService.GetByEmailCaseInsensitiveAsync(user.Email);
            if (emailExists != null && emailExists.Id != id)
            {
                ModelState.AddModelError("Email", "Cet email est deja utilise par un autre utilisateur.");
                user.Role = existingUser.Role;
                user.Actif = existingUser.Actif;
                return View(user);
            }

            existingUser.Nom = user.Nom;
            existingUser.Prenom = user.Prenom;
            existingUser.Email = user.Email;
            existingUser.Telephone = user.Telephone;
            existingUser.Adresse = user.Adresse;
            existingUser.Ville = user.Ville;
            existingUser.CodePostal = user.CodePostal;

            await _userService.UpdateAsync(id, existingUser);

            await _logService.CreateAsync(new Log
            {
                UserId = actor.Id,
                UserName = actor.Email,
                Action = "Modification utilisateur",
                Description = $"Utilisateur modifie: {existingUser.Email}",
                Entite = "User",
                EntiteId = id
            });

            TempData["Success"] = "Utilisateur modifie avec succes.";
            return RedirectToAction("Index");
        }

        // GET: Users/Delete/5 (Admin only)
        public async Task<IActionResult> Delete(string id)
        {
            var actor = await GetCurrentAuthenticatedUserAsync();
            if (actor == null)
            {
                return RedirectToAction("Login");
            }

            var user = await _userService.GetByIdAsync(id);
            if (user == null)
            {
                return NotFound();
            }

            if (!RolePermissions.CanDeleteManagedUser(actor.Role, actor.Id, user, await GetSuperAdminCountAsync()))
            {
                TempData["Error"] = "Vous n'avez pas l'autorisation de supprimer cet utilisateur.";
                return RedirectToAction("Index");
            }

            return View(user);
        }

        // POST: Users/Delete/5 (Admin only)
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            var actor = await GetCurrentAuthenticatedUserAsync();
            if (actor == null)
            {
                return RedirectToAction("Login");
            }

            var user = await _userService.GetByIdAsync(id);
            if (user == null)
            {
                TempData["Error"] = "Utilisateur introuvable.";
                return RedirectToAction("Index");
            }

            if (!RolePermissions.CanDeleteManagedUser(actor.Role, actor.Id, user, await GetSuperAdminCountAsync()))
            {
                TempData["Error"] = "Vous n'avez pas l'autorisation de supprimer cet utilisateur.";
                return RedirectToAction("Index");
            }

            await _userService.DeleteAsync(id);

            await _logService.CreateAsync(new Log
            {
                UserId = actor.Id,
                UserName = actor.Email,
                Action = "Suppression utilisateur",
                Description = $"Utilisateur supprime par administration: {user.Email}",
                Entite = "User",
                EntiteId = id
            });

            TempData["Success"] = "Utilisateur supprime avec succes.";
            return RedirectToAction("Index");
        }

        // POST: Users/UpdateStatus/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStatus(string id, bool makeActive)
        {
            var actor = await GetCurrentAuthenticatedUserAsync();
            if (actor == null)
            {
                return RedirectToAction("Login");
            }

            var user = await _userService.GetByIdAsync(id);
            if (user == null)
            {
                TempData["Error"] = "Utilisateur introuvable.";
                return RedirectToAction("Index");
            }

            var superAdminCount = await GetSuperAdminCountAsync();
            if (!RolePermissions.CanToggleUserActive(actor.Role, actor.Id, user, superAdminCount))
            {
                TempData["Error"] = "Vous n'avez pas l'autorisation de modifier le statut de cet utilisateur.";
                return RedirectToAction("Index");
            }

            var wasActive = user.Actif;
            user.Actif = !user.Actif;
            await _userService.UpdateAsync(id, user);

            var updatedUser = await _userService.GetByIdAsync(id);
            if (updatedUser == null || updatedUser.Actif == wasActive)
            {
                TempData["Error"] = "La mise a jour du statut a echoue. Veuillez reessayer.";
                return RedirectToAction("Index");
            }

            var isNowActive = updatedUser.Actif;

            await _logService.CreateAsync(new Log
            {
                UserId = actor.Id,
                UserName = actor.Email,
                Action = isNowActive ? "Reactivation utilisateur" : "Desactivation utilisateur",
                Description = isNowActive
                    ? $"Utilisateur reactive: {user.Email}"
                    : $"Utilisateur desactive: {user.Email}",
                Entite = "User",
                EntiteId = id
            });

            TempData["Success"] = isNowActive
                ? "Le compte a ete reactive avec succes."
                : "Le compte a ete desactive avec succes.";
            return RedirectToAction("Index");
        }

        // POST: Users/ChangeRole/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangeRole(string id, string role)
        {
            var actor = await GetCurrentAuthenticatedUserAsync();
            if (actor == null)
            {
                return RedirectToAction("Login");
            }

            var user = await _userService.GetByIdAsync(id);
            if (user == null)
            {
                TempData["Error"] = "Utilisateur introuvable.";
                return RedirectToAction("Index");
            }

            var requestedRole = (role ?? string.Empty).Trim();
            if (!string.Equals(requestedRole, RolePermissions.AdminRole, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(requestedRole, RolePermissions.UserRole, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(requestedRole, RolePermissions.LivreurRole, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(requestedRole, RolePermissions.LegacyUserRole, StringComparison.OrdinalIgnoreCase))
            {
                TempData["Error"] = "Le role demande n'est pas valide.";
                return RedirectToAction("Index");
            }

            var normalizedRole = RolePermissions.NormalizeRoleForStorage(requestedRole);
            if (!RolePermissions.CanChangeManagedRole(actor.Role, actor.Id, user, normalizedRole))
            {
                TempData["Error"] = "Vous n'avez pas l'autorisation de modifier le role de cet utilisateur.";
                return RedirectToAction("Index");
            }

            var previousRole = RolePermissions.GetDisplayRoleLabel(user.Role);
            user.Role = normalizedRole;
            await _userService.UpdateAsync(id, user);

            await _logService.CreateAsync(new Log
            {
                UserId = actor.Id,
                UserName = actor.Email,
                Action = "Changement role utilisateur",
                Description = $"Role modifie de {previousRole} vers {RolePermissions.GetDisplayRoleLabel(normalizedRole)} pour {user.Email}",
                Entite = "User",
                EntiteId = id
            });

            TempData["Success"] = $"Le role de {user.Email} a ete mis a jour.";
            return RedirectToAction("Index");
        }

        // POST: Users/DeleteOwnAccount
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteOwnAccount(string currentPassword)
        {
            var actor = await GetCurrentAuthenticatedUserAsync();
            if (actor == null)
            {
                return RedirectToAction("Login");
            }

            if (RolePermissions.IsSuperAdmin(actor.Role))
            {
                TempData["Error"] = "Un compte SuperAdmin ne peut pas etre supprime depuis cette interface.";
                return RedirectToAction("Profile");
            }

            if (string.IsNullOrWhiteSpace(currentPassword))
            {
                TempData["Error"] = "Veuillez saisir votre mot de passe actuel pour confirmer la suppression.";
                TempData["OpenDeletePanel"] = "true";
                return RedirectToAction("Profile");
            }

            if (!BCrypt.Net.BCrypt.Verify(currentPassword, actor.MotDePasse))
            {
                TempData["Error"] = "Le mot de passe actuel est incorrect.";
                TempData["OpenDeletePanel"] = "true";
                return RedirectToAction("Profile");
            }

            var actorId = actor.Id!;
            var actorEmail = actor.Email;
            await _userService.DeleteAsync(actorId);

            await _logService.CreateAsync(new Log
            {
                UserId = actorId,
                UserName = actorEmail,
                Action = "Suppression compte utilisateur",
                Description = $"Compte supprime par son proprietaire: {actorEmail}",
                Entite = "User",
                EntiteId = actorId
            });

            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            HttpContext.Session.Clear();
            TempData["Success"] = "Votre compte a ete supprime avec succes.";
            return RedirectToAction("Index", "Home");
        }

        private async Task SignInUserAsync(User user, string normalizedRole)
        {
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id!),
                new Claim(ClaimTypes.Name, $"{user.Prenom} {user.Nom}"),
                new Claim(ClaimTypes.Email, user.Email),
                new Claim(ClaimTypes.Role, normalizedRole)
            };

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            var principal = new ClaimsPrincipal(identity);
            var authProperties = new AuthenticationProperties
            {
                IsPersistent = true,
                AllowRefresh = true,
                ExpiresUtc = DateTimeOffset.UtcNow.Add(AuthenticationCookieLifetime)
            };

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                principal,
                authProperties);
        }

        private async Task<User?> GetCurrentAuthenticatedUserAsync()
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrWhiteSpace(userId))
            {
                return null;
            }

            var user = await _userService.GetByIdAsync(userId);
            if (user == null || !user.Actif)
            {
                await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                HttpContext.Session.Clear();
                return null;
            }

            HttpContext.Session.SetString("UserName", $"{user.Prenom} {user.Nom}");
            HttpContext.Session.SetString("UserEmail", user.Email);
            HttpContext.Session.SetString("UserRole", RolePermissions.NormalizeRoleForStorage(user.Role));
            return user;
        }

        private async Task<int> GetSuperAdminCountAsync()
        {
            var users = await _userService.GetAllAsync();
            return users.Count(u => RolePermissions.IsSuperAdmin(u.Role));
        }

        private void PopulateUserEditViewData(User actor, User target, int superAdminCount)
        {
            ViewBag.ActorRole = RolePermissions.NormalizeRoleForStorage(actor.Role);
            ViewBag.ActorId = actor.Id;
            ViewBag.CanToggleStatus = RolePermissions.CanToggleUserActive(actor.Role, actor.Id, target, superAdminCount);
            ViewBag.CanPromoteToAdmin = RolePermissions.CanChangeManagedRole(actor.Role, actor.Id, target, RolePermissions.AdminRole);
            ViewBag.CanAssignLivreur = RolePermissions.CanChangeManagedRole(actor.Role, actor.Id, target, RolePermissions.LivreurRole);
            ViewBag.CanDemoteToUser = RolePermissions.CanChangeManagedRole(actor.Role, actor.Id, target, RolePermissions.UserRole);
            ViewBag.NormalizedTargetRole = RolePermissions.NormalizeRoleForStorage(target.Role);
        }

        private static void SetEmailVerificationCode(User user, string code)
        {
            var now = DateTime.UtcNow;
            user.EmailVerificationCode = BCrypt.Net.BCrypt.HashPassword(code);
            user.EmailVerificationCodeCreatedAt = now;
            user.EmailVerificationCodeExpiresAt = now.AddMinutes(10);
        }

        private static void SetPasswordResetCode(User user, string code)
        {
            var now = DateTime.UtcNow;
            user.PasswordResetCode = BCrypt.Net.BCrypt.HashPassword(code);
            user.PasswordResetCodeCreatedAt = now;
            user.PasswordResetCodeExpiresAt = now.AddMinutes(10);
        }

        private static void SetPendingEmailChangeVerification(User user, string pendingEmail, string code)
        {
            var now = DateTime.UtcNow;
            user.PendingEmail = pendingEmail;
            user.PendingEmailVerificationCode = BCrypt.Net.BCrypt.HashPassword(code);
            user.PendingEmailVerificationCodeCreatedAt = now;
            user.PendingEmailVerificationCodeExpiresAt = now.AddMinutes(10);
        }

        private static void ClearPendingEmailChangeVerification(User user)
        {
            user.PendingEmail = null;
            user.PendingEmailVerificationCode = null;
            user.PendingEmailVerificationCodeCreatedAt = null;
            user.PendingEmailVerificationCodeExpiresAt = null;
        }

        private static EmailVerificationCodeViewModel BuildEmailVerificationViewModel(User user)
        {
            return new EmailVerificationCodeViewModel
            {
                Email = user.Email,
                MaskedEmail = MaskEmail(user.Email),
                ExpiresAt = user.EmailVerificationCodeExpiresAt
            };
        }

        private static ResetPasswordViewModel BuildResetPasswordViewModel(User user)
        {
            return new ResetPasswordViewModel
            {
                Email = user.Email,
                MaskedEmail = MaskEmail(user.Email),
                ExpiresAt = user.PasswordResetCodeExpiresAt
            };
        }

        private static VerifyNewEmailViewModel BuildVerifyNewEmailViewModel(User user)
        {
            return new VerifyNewEmailViewModel
            {
                CurrentEmail = user.Email,
                PendingEmail = user.PendingEmail ?? string.Empty,
                MaskedPendingEmail = string.IsNullOrWhiteSpace(user.PendingEmail) ? string.Empty : MaskEmail(user.PendingEmail),
                ExpiresAt = user.PendingEmailVerificationCodeExpiresAt
            };
        }

        private static string MaskEmail(string email)
        {
            var parts = email.Split('@');
            if (parts.Length != 2)
            {
                return email;
            }

            var local = parts[0];
            var domain = parts[1];

            if (string.IsNullOrEmpty(local))
            {
                return $"***@{domain}";
            }

            if (local.Length == 1)
            {
                return $"{local}***@{domain}";
            }

            return $"{local[..2]}***@{domain}";
        }

        private static int GetCodeCooldownRemainingSeconds(DateTime? createdAtUtc)
        {
            return SecurityRules.GetCooldownRemainingSeconds(createdAtUtc, DateTime.UtcNow);
        }
    }
}
