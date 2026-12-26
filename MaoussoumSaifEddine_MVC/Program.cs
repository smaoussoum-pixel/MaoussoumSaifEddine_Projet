using MaoussoumSaifEddine_MVC.Data;
using MaoussoumSaifEddine_MVC.Entity;
using MaoussoumSaifEddine_MVC.Models;
using MaoussoumSaifEddine_MVC.Services;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Base de données SQL Server via EF Core
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("La chaîne de connexion 'DefaultConnection' est introuvable.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

// ASP.NET Core Identity avec gestion des rôles (Admin, Barber, Client)
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequiredLength = 6;
    options.User.RequireUniqueEmail = true;
    options.SignIn.RequireConfirmedAccount = false;
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.SlidingExpiration = true;
    options.ExpireTimeSpan = TimeSpan.FromHours(12);
});

// Options fortement typées (appsettings.json)
builder.Services.Configure<SalonOptions>(builder.Configuration.GetSection(SalonOptions.SectionName));
builder.Services.Configure<LoyaltyOptions>(builder.Configuration.GetSection(LoyaltyOptions.SectionName));
builder.Services.Configure<RetentionOptions>(builder.Configuration.GetSection(RetentionOptions.SectionName));
builder.Services.Configure<UploadOptions>(builder.Configuration.GetSection(UploadOptions.SectionName));
builder.Services.Configure<AzureOpenAIOptions>(builder.Configuration.GetSection(AzureOpenAIOptions.SectionName));

// Limite des formulaires multipart (portrait max 5 Mo + marge pour les champs)
builder.Services.Configure<FormOptions>(options => options.MultipartBodyLengthLimit = 6 * 1024 * 1024);

// Services métier (logique applicative)
builder.Services.AddScoped<ILoyaltyService, LoyaltyService>();
builder.Services.AddScoped<IReferralService, ReferralService>();
builder.Services.AddScoped<IBookingService, BookingService>();
builder.Services.AddScoped<IRetentionService, RetentionService>();
builder.Services.AddScoped<IAdminService, AdminService>();
builder.Services.AddSingleton<IQrCodeService, QrCodeService>();
builder.Services.AddHttpClient<IHairstyleAiService, HairstyleAiService>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(45);
});

// Relance automatique des clients inactifs (>= 14 jours)
builder.Services.AddHostedService<RetentionBackgroundService>();

builder.Services.AddControllersWithViews();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

// Initialisation de la base de données (migrations + SeedData idempotent, ignoré en design-time EF)
if (!EF.IsDesignTime)
{
    await SeedData.InitializeAsync(app.Services);
}

app.Run();
