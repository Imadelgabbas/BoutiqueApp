using BoutiqueApp.Data;
using BoutiqueApp.Services;
using BoutiqueApp.Services.Interfaces;

var builder = WebApplication.CreateBuilder(args);

// Configuration MongoDB
builder.Services.Configure<MongoDbSettings>(
    builder.Configuration.GetSection("MongoDbSettings"));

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
builder.Services.AddScoped<ISettingsService, SettingsService>();
builder.Services.AddScoped<ICategorieService, CategorieService>();
builder.Services.AddScoped<ContactMessageService>();
builder.Services.AddScoped<EmailSender>();
builder.Services.AddScoped<CategorySeederService>();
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

// Seed categories on startup
using (var scope = app.Services.CreateScope())
{
    try
    {
        var seeder = scope.ServiceProvider.GetRequiredService<CategorySeederService>();
        await seeder.SeedCategoriesAsync();
        
        var subcategoryInit = scope.ServiceProvider.GetRequiredService<SubcategoryInitializerService>();
        await subcategoryInit.InitializeSubcategoriesAsync();
    }
    catch (Exception ex)
    {
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "Error during database seeding. Make sure MongoDB is running on localhost:27017");
        // Continue anyway - don't crash the app if seeding fails
    }
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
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
