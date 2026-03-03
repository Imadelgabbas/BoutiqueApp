using Microsoft.AspNetCore.Mvc;
using BoutiqueApp.Models;
using BoutiqueApp.Services;
using BoutiqueApp.Services.Interfaces;
using BoutiqueApp.Utilities;

namespace BoutiqueApp.Controllers
{
    public class UsersController : Controller
    {
        private readonly IUserService _userService;
        private readonly ILogService _logService;
        private readonly EmailSender _emailSender;

        public UsersController(IUserService userService, ILogService logService, EmailSender emailSender)
        {
            _userService = userService;
            _logService = logService;
            _emailSender = emailSender;
        }

        // GET: Users (Admin only)
        public async Task<IActionResult> Index()
        {
            if (HttpContext.Session.GetString("UserRole") != "Admin")
            {
                return RedirectToAction("Login");
            }
            var users = await _userService.GetAllAsync();
            return View(users);
        }

        // GET: Users/Register
        public IActionResult Register()
        {
            return View();
        }

        // POST: Users/Register
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(User user)
        {
            if (ModelState.IsValid)
            {
                var existingUser = await _userService.GetByEmailAsync(user.Email);
                if (existingUser != null)
                {
                    ModelState.AddModelError("Email", "Cet email est déjà utilisé.");
                    return View(user);
                }

                user.Role = "Client";
                user.IsEmailConfirmed = false;
                user.EmailConfirmToken = TokenGenerator.GenerateEmailConfirmationToken();
                user.EmailConfirmTokenExpiry = DateTime.Now.AddHours(24);

                await _userService.CreateAsync(user);

                // Try to send confirmation email, but don't fail if SMTP is not configured
                try
                {
                    var confirmationLink = Url.Action("ConfirmEmail", "Users", 
                        new { email = user.Email, token = user.EmailConfirmToken }, 
                        protocol: HttpContext.Request.Scheme) ?? "http://localhost:5000/Users/ConfirmEmail";

                    await _emailSender.SendEmailConfirmationAsync(user.Email, confirmationLink, $"{user.Prenom} {user.Nom}");

                    TempData["Success"] = "Inscription réussie! Un email de confirmation a été envoyé à votre adresse email. Veuillez confirmer votre email avant de vous connecter.";
                }
                catch
                {
                    // If email sending fails, still allow registration but mark as confirmed to allow login
                    // This is temporary - remove this catch block when SMTP is properly configured
                    user.IsEmailConfirmed = true;
                    await _userService.UpdateAsync(user.Id!, user);
                    
                    TempData["Success"] = "Inscription réussie! Vous pouvez maintenant vous connecter.";
                }

                await _logService.CreateAsync(new Log
                {
                    Action = "Inscription",
                    Description = $"Nouvel utilisateur inscrit: {user.Email}",
                    Entite = "User",
                    EntiteId = user.Id,
                    UserName = user.Email
                });

                return RedirectToAction("Login");
            }
            return View(user);
        }

        // GET: Users/ConfirmEmail
        public async Task<IActionResult> ConfirmEmail(string email, string token)
        {
            if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(token))
            {
                TempData["Error"] = "Lien de confirmation invalide.";
                return RedirectToAction("Login");
            }

            var user = await _userService.GetByEmailAsync(email);
            if (user == null)
            {
                TempData["Error"] = "Utilisateur non trouvé.";
                return RedirectToAction("Login");
            }

            if (user.IsEmailConfirmed)
            {
                TempData["Success"] = "Votre email a déjà été confirmé.";
                return RedirectToAction("Login");
            }

            if (user.EmailConfirmToken != token)
            {
                TempData["Error"] = "Lien de confirmation invalide.";
                return RedirectToAction("Login");
            }

            if (user.EmailConfirmTokenExpiry < DateTime.Now)
            {
                TempData["Error"] = "Le lien de confirmation a expiré. Veuillez vous réinscrire.";
                return RedirectToAction("Register");
            }

            user.IsEmailConfirmed = true;
            user.EmailConfirmToken = null;
            user.EmailConfirmTokenExpiry = null;

            await _userService.UpdateAsync(user.Id!, user);

            await _logService.CreateAsync(new Log
            {
                Action = "Confirmation email",
                Description = $"Email confirmé: {user.Email}",
                Entite = "User",
                EntiteId = user.Id,
                UserName = user.Email
            });

            TempData["Success"] = "Votre email a été confirmé avec succès! Vous pouvez maintenant vous connecter.";
            return RedirectToAction("Login");
        }

        // GET: Users/Login
        public IActionResult Login()
        {
            return View();
        }

        // POST: Users/Login
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(string email, string password)
        {
            var (user, reason) = await _userService.AuthenticateAsyncWithReason(email, password);
            
            if (user != null)
            {
                // Email confirmation check - remove this when SMTP is configured
                // if (!user.IsEmailConfirmed)
                // {
                //     ModelState.AddModelError("", "Veuillez confirmer votre email avant de vous connecter.");
                //     return View();
                // }

                HttpContext.Session.SetString("UserId", user.Id!);
                HttpContext.Session.SetString("UserName", $"{user.Prenom} {user.Nom}");
                HttpContext.Session.SetString("UserEmail", user.Email);
                HttpContext.Session.SetString("UserRole", user.Role);

                await _logService.CreateAsync(new Log
                {
                    UserId = user.Id,
                    UserName = user.Email,
                    Action = "Connexion",
                    Description = $"Connexion réussie",
                    Entite = "User",
                    EntiteId = user.Id,
                    AdresseIP = HttpContext.Connection.RemoteIpAddress?.ToString()
                });

                if (user.Role == "Admin")
                {
                    return RedirectToAction("Index", "Admin");
                }
                return RedirectToAction("Index", "Produits");
            }

            // Display specific error message based on reason
            if (reason == "account_inactive")
            {
                ModelState.AddModelError("", "Votre compte est inactif. Veuillez contacter le support.");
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
                    Action = "Déconnexion",
                    Description = "Déconnexion réussie",
                    Entite = "User",
                    EntiteId = userId
                });
            }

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

        // POST: Users/UpdateProfile (User can update their profile including email)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateProfile(User user)
        {
            var userId = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login");
            }

            ModelState.Remove("MotDePasse");

            if (ModelState.IsValid)
            {
                var existingUser = await _userService.GetByIdAsync(userId);
                if (existingUser == null)
                {
                    return NotFound();
                }

                // Check if email is being changed and if it's already used by another user
                if (existingUser.Email != user.Email)
                {
                    var emailExists = await _userService.GetByEmailAsync(user.Email);
                    if (emailExists != null && emailExists.Id != userId)
                    {
                        TempData["Error"] = "Cet email est déjà utilisé par un autre utilisateur.";
                        return RedirectToAction("Profile");
                    }
                }

                // Update all fields including email
                existingUser.Nom = user.Nom;
                existingUser.Prenom = user.Prenom;
                existingUser.Email = user.Email;
                existingUser.Telephone = user.Telephone;
                existingUser.Adresse = user.Adresse;
                existingUser.Ville = user.Ville;
                existingUser.CodePostal = user.CodePostal;
                existingUser.Pays = user.Pays;
                // Password and Role remain unchanged - existingUser.MotDePasse and existingUser.Role stay the same
                
                // Explicitly preserve the password to avoid any issues in UpdateAsync
                existingUser.MotDePasse = existingUser.MotDePasse;

                await _userService.UpdateAsync(userId, existingUser);
                HttpContext.Session.SetString("UserName", $"{user.Prenom} {user.Nom}");
                HttpContext.Session.SetString("UserEmail", user.Email);

                await _logService.CreateAsync(new Log
                {
                    UserId = userId,
                    UserName = existingUser.Email,
                    Action = "Modification profil",
                    Description = $"Profil utilisateur modifié",
                    Entite = "User",
                    EntiteId = userId
                });

                TempData["Success"] = "Profil mis à jour avec succès!";
                return RedirectToAction("Profile");
            }

            return View("Profile", user);
        }

        // POST: Users/Profile (Legacy - redirects to UpdateProfile)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Profile(User user)
        {
            return await UpdateProfile(user);
        }

        // GET: Users/Edit/5 (Admin only)
        public async Task<IActionResult> Edit(string id)
        {
            if (HttpContext.Session.GetString("UserRole") != "Admin")
            {
                return RedirectToAction("Login");
            }

            var user = await _userService.GetByIdAsync(id);
            if (user == null)
            {
                return NotFound();
            }
            return View(user);
        }

        // POST: Users/Edit/5 (Admin only)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, User user)
        {
            if (HttpContext.Session.GetString("UserRole") != "Admin")
            {
                return RedirectToAction("Login");
            }

            ModelState.Remove("MotDePasse");

            if (!ModelState.IsValid)
            {
                return View(user);
            }

            var existingUser = await _userService.GetByIdAsync(id);
            if (existingUser == null)
            {
                return NotFound();
            }

            existingUser.Nom = user.Nom;
            existingUser.Prenom = user.Prenom;
            existingUser.Email = user.Email;
            existingUser.Telephone = user.Telephone;
            existingUser.Adresse = user.Adresse;
            existingUser.Ville = user.Ville;
            existingUser.CodePostal = user.CodePostal;
            existingUser.Role = user.Role;
            existingUser.Actif = user.Actif;

            await _userService.UpdateAsync(id, existingUser);

            await _logService.CreateAsync(new Log
            {
                UserId = HttpContext.Session.GetString("UserId"),
                UserName = HttpContext.Session.GetString("UserEmail"),
                Action = "Modification utilisateur",
                Description = $"Utilisateur modifié: {existingUser.Email}",
                Entite = "User",
                EntiteId = id
            });

            TempData["Success"] = "Utilisateur modifié avec succès!";
            return RedirectToAction("Index");
        }

        // GET: Users/Delete/5 (Admin only)
        public async Task<IActionResult> Delete(string id)
        {
            if (HttpContext.Session.GetString("UserRole") != "Admin")
            {
                return RedirectToAction("Login");
            }

            var user = await _userService.GetByIdAsync(id);
            if (user == null)
            {
                return NotFound();
            }
            return View(user);
        }

        // POST: Users/Delete/5 (Admin only)
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            if (HttpContext.Session.GetString("UserRole") != "Admin")
            {
                return RedirectToAction("Login");
            }

            var user = await _userService.GetByIdAsync(id);
            if (user != null)
            {
                await _userService.DeleteAsync(id);

                await _logService.CreateAsync(new Log
                {
                    UserId = HttpContext.Session.GetString("UserId"),
                    UserName = HttpContext.Session.GetString("UserEmail"),
                    Action = "Suppression utilisateur",
                    Description = $"Utilisateur supprimé: {user.Email}",
                    Entite = "User",
                    EntiteId = id
                });
            }

            TempData["Success"] = "Utilisateur supprimé avec succès!";
            return RedirectToAction("Index");
        }
    }
}
