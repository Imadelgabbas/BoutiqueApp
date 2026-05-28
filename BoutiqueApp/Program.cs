using BoutiqueApp.Data;
using BoutiqueApp.Services;
using BoutiqueApp.Services.Interfaces;

var builder = WebApplication.CreateBuilder(args);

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
builder.Services.AddScoped<IPaiementService, PaiementService>();
builder.Services.AddScoped<ILogService, LogService>();
builder.Services.AddScoped<ISupportTicketService, SupportTicketService>();
builder.Services.AddScoped<IPanierService, PanierService>();
builder.Services.AddScoped<IWishlistService, WishlistService>();
builder.Services.AddScoped<ISettingsService, SettingsService>();
builder.Services.AddScoped<ICategorieService, CategorieService>();
builder.Services.AddScoped<IImageUploadService, ImageUploadService>();
builder.Services.AddScoped<ContactMessageService>();
builder.Services.AddScoped<EmailSender>();
builder.Services.AddScoped<CategorySeederService>();
builder.Services.AddScoped<LeatherShoesSeederService>();
builder.Services.AddScoped<StoreInitializationService>();
builder.Services.AddScoped<SubcategoryInitializerService>();

// Configuration des sessions
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

builder.Services.AddControllersWithViews();
builder.Services.AddHttpContextAccessor();

var app = builder.Build();

// Initialize MongoDB store data on startup
using (var scope = app.Services.CreateScope())
{
    try
    {
        var storeInitialization = scope.ServiceProvider.GetRequiredService<StoreInitializationService>();
        await storeInitialization.EnsureStoreDataAsync();
    }
    catch (Exception ex)
    {
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "Error during store initialization. The application will continue to run.");
        // Continue anyway - don't crash the app if seeding fails
    }
}

// TEMPORARY FOR AZURE DIAGNOSTICS: Show detailed error pages in production
// This will display the full stack trace to help diagnose the HTTP 500 errors on Login/Register pages
app.UseDeveloperExceptionPage();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseSession();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
