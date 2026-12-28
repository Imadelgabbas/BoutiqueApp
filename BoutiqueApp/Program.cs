using BoutiqueApp.Data;
using BoutiqueApp.Services;
using BoutiqueApp.Services.Interfaces;
using BoutiqueApp.Utilities;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using System.Security.Claims;
using System.Threading.RateLimiting;
using MongoDB.Driver;

var builder = WebApplication.CreateBuilder(args);
var configuredUrls = builder.Configuration["ASPNETCORE_URLS"]
    ?? builder.Configuration["urls"]
    ?? string.Empty;
var isAzureHosted = !string.IsNullOrWhiteSpace(builder.Configuration["WEBSITE_INSTANCE_ID"])
    || !string.IsNullOrWhiteSpace(builder.Configuration["WEBSITE_SITE_NAME"])
    || !string.IsNullOrWhiteSpace(builder.Configuration["WEBSITE_HOSTNAME"]);
var isLocalHttpRun = !isAzureHosted
    && (string.IsNullOrWhiteSpace(configuredUrls)
        || configuredUrls
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(url => url.StartsWith("http://localhost", StringComparison.OrdinalIgnoreCase)
                || url.StartsWith("http://127.0.0.1", StringComparison.OrdinalIgnoreCase)
                || url.StartsWith("http://[::1]", StringComparison.OrdinalIgnoreCase)));
var cookieSecurePolicy = builder.Environment.IsDevelopment() || isLocalHttpRun
    ? CookieSecurePolicy.SameAsRequest
    : CookieSecurePolicy.Always;
var authenticationCookieLifetime = TimeSpan.FromDays(30);

// Configuration MongoDB
builder.Services.Configure<MongoDbSettings>(
    builder.Configuration.GetSection("MongoDbSettings"));
builder.Services.Configure<CloudinarySettings>(
    builder.Configuration.GetSection("CloudinarySettings"));

// Enregistrement du contexte MongoDB
builder.Services.AddSingleton<MongoDbContext>();

// Enregistrement des services
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IProduitService, ProduitService>();
builder.Services.AddScoped<ICommandeService, CommandeService>();
builder.Services.AddScoped<IDeliveryOrderStore, DeliveryOrderStore>();
builder.Services.AddScoped<ICashDeliveryService, CashDeliveryService>();
builder.Services.AddScoped<IPaiementService, PaiementService>();
builder.Services.AddScoped<ILogService, LogService>();
builder.Services.AddScoped<ISupportTicketService, SupportTicketService>();
builder.Services.AddScoped<IPanierService, PanierService>();
builder.Services.AddScoped<IWishlistService, WishlistService>();
builder.Services.AddScoped<ISettingsService, SettingsService>();
builder.Services.AddScoped<ICategorieService, CategorieService>();
builder.Services.AddScoped<IImageUploadService, ImageUploadService>();
builder.Services.AddScoped<IHeroSettingsService, HeroSettingsService>();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<ContactMessageService>();
builder.Services.AddScoped<EmailSender>();

// Configuration des sessions
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SecurePolicy = cookieSecurePolicy;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.Name = "MaisonCuir.Session";
});

// Add CSRF protection
builder.Services.AddAntiforgery(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = cookieSecurePolicy;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.Name = "MaisonCuir.CSRF";
});

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "MaisonCuir.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.IsEssential = true;
        options.Cookie.SecurePolicy = cookieSecurePolicy;
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.Cookie.MaxAge = authenticationCookieLifetime;
        options.LoginPath = "/Users/Login";
        options.LogoutPath = "/Users/Logout";
        options.AccessDeniedPath = "/Users/Login";
        options.ExpireTimeSpan = authenticationCookieLifetime;
        options.SlidingExpiration = true;
    });

builder.Services.AddAuthorization();
builder.Services.AddControllersWithViews();
builder.Services.AddHttpContextAccessor();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        const string loginRateLimitMessage = "Trop de tentatives. Réessayez dans 15 minutes.";

        if (HttpMethods.IsPost(context.HttpContext.Request.Method)
            && context.HttpContext.Request.Path.Equals("/Users/Login", StringComparison.OrdinalIgnoreCase))
        {
            context.HttpContext.Session.SetString("LoginRateLimitError", loginRateLimitMessage);
            context.HttpContext.Response.Redirect("/Users/Login");
            return;
        }

        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        await context.HttpContext.Response.WriteAsync(loginRateLimitMessage, cancellationToken);
    };

    options.AddPolicy("LoginPost", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(15),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});

var app = builder.Build();
var shouldUseHttpsRedirection = !isLocalHttpRun
    && (!app.Environment.IsDevelopment()
        || configuredUrls.Contains("https://", StringComparison.OrdinalIgnoreCase));

// Add security HTTP headers middleware
app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers["X-Content-Type-Options"] = "nosniff";
    headers["X-Frame-Options"] = "DENY";
    headers["X-XSS-Protection"] = "1; mode=block";
    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    await next();
});

// Configure exception handling
if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

if (shouldUseHttpsRedirection)
{
    app.UseHttpsRedirection();
}
app.UseStaticFiles();
app.UseRouting();
app.UseSession();
app.UseAuthentication();
app.Use(async (context, next) =>
{
    if (context.User.Identity?.IsAuthenticated == true)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            context.Session.Clear();
            await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        }
        else
        {
            var userService = context.RequestServices.GetRequiredService<IUserService>();
            var user = await userService.GetByIdAsync(userId);

            if (user == null || !user.Actif)
            {
                context.Session.Clear();
                await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            }
            else
            {
                context.Session.SetString("UserId", user.Id!);
                context.Session.SetString("UserName", $"{user.Prenom} {user.Nom}");
                context.Session.SetString("UserEmail", user.Email);
                context.Session.SetString("UserRole", RolePermissions.NormalizeRoleForStorage(user.Role));
            }
        }
    }

    else
    {
        context.Session.Remove("UserId");
        context.Session.Remove("UserRole");
    }
    await next();
});
app.UseRateLimiter();
app.UseAuthorization();

app.MapGet("/health/live", () => Results.Ok());
app.MapGet("/health/ready", async (MongoDbContext mongo, CancellationToken aborted) =>
{
    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(aborted);
    timeout.CancelAfter(TimeSpan.FromSeconds(3));
    try
    {
        await mongo.Produits.Database.RunCommandAsync<MongoDB.Bson.BsonDocument>(
            new MongoDB.Bson.BsonDocument("ping", 1), cancellationToken: timeout.Token);
        return Results.Ok();
    }
    catch (Exception ex) when (ex is MongoException or TimeoutException or OperationCanceledException)
    {
        return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
