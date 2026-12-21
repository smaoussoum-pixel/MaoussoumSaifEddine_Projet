using MaoussoumSaifEddine_MVC.Entity;
using MaoussoumSaifEddine_MVC.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MaoussoumSaifEddine_MVC.Data;

public static class SeedData
{
    public static async Task InitializeAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

        await context.Database.MigrateAsync();

        // 1. Rôles
        foreach (var role in AppRoles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        // 2. Admin (1)
        await EnsureUserAsync(
            userManager,
            email: "admin@maoussoumbarber.com",
            password: "Admin123!",
            fullName: "Saif Eddine Maoussoum",
            phone: "0600000001",
            referralCode: "ADMIN001",
            role: AppRoles.Admin,
            marketingOptIn: false);

        // 3. Barbiers (2)
        var barberUser1 = await EnsureUserAsync(
            userManager,
            email: "karim.barber@maoussoumbarber.com",
            password: "Barber123!",
            fullName: "Karim Benali",
            phone: "0600000010",
            referralCode: "BARB0001",
            role: AppRoles.Barber,
            marketingOptIn: false);

        var barberUser2 = await EnsureUserAsync(
            userManager,
            email: "youssef.barber@maoussoumbarber.com",
            password: "Barber123!",
            fullName: "Youssef El Amrani",
            phone: "0600000011",
            referralCode: "BARB0002",
            role: AppRoles.Barber,
            marketingOptIn: false);

        var barber1 = await context.Barbers.FirstOrDefaultAsync(b => b.UserId == barberUser1.Id);
        if (barber1 == null)
        {
            barber1 = new Barber
            {
                FullName = barberUser1.FullName,
                Specialty = "Dégradé américain, Taper & Design",
                IsActive = true,
                UserId = barberUser1.Id
            };
            context.Barbers.Add(barber1);
        }

        var barber2 = await context.Barbers.FirstOrDefaultAsync(b => b.UserId == barberUser2.Id);
        if (barber2 == null)
        {
            barber2 = new Barber
            {
                FullName = barberUser2.FullName,
                Specialty = "Barbe sculptée, Rasage traditionnel & Coupe classique",
                IsActive = true,
                UserId = barberUser2.Id
            };
            context.Barbers.Add(barber2);
        }

        await context.SaveChangesAsync();

        // 4. Prestations (ServiceItems)
        if (!await context.ServiceItems.AnyAsync())
        {
            context.ServiceItems.AddRange(
                new ServiceItem
                {
                    Name = "Coupe Classique",
                    Description = "Coupe aux ciseaux ou tondeuse avec finitions soignées.",
                    Price = 100m,
                    DurationMinutes = 30,
                    IsActive = true
                },
                new ServiceItem
                {
                    Name = "Dégradé Américain (Fade)",
                    Description = "Dégradé progressif à blanc avec contours précis.",
                    Price = 120m,
                    DurationMinutes = 35,
                    IsActive = true
                },
                new ServiceItem
                {
                    Name = "Taille de Barbe",
                    Description = "Traçage au rasoir, égalisation et huile nourrissante.",
                    Price = 60m,
                    DurationMinutes = 20,
                    IsActive = true
                },
                new ServiceItem
                {
                    Name = "Forfait Coupe + Barbe",
                    Description = "Prestation complète coupe au choix + entretien barbe.",
                    Price = 150m,
                    DurationMinutes = 50,
                    IsActive = true
                },
                new ServiceItem
                {
                    Name = "Soin Visage & Serviette Chaude",
                    Description = "Rituel détente serviette chaude, gommage et masque purifiant.",
                    Price = 90m,
                    DurationMinutes = 25,
                    IsActive = true
                }
            );
            await context.SaveChangesAsync();
        }

        var coupeService = await context.ServiceItems.FirstAsync(s => s.Name == "Coupe Classique");
        var forfaitService = await context.ServiceItems.FirstAsync(s => s.Name == "Forfait Coupe + Barbe");

        // 5. Clients (3)
        // Client 1 : à 4/5 coupes validées (prochaine coupe = barbe offerte)
        var client4Sur5 = await EnsureUserAsync(
            userManager,
            email: "amine.client@maoussoumbarber.com",
            password: "Client123!",
            fullName: "Amine Tazi",
            phone: "0611111111",
            referralCode: "AMINE2026",
            role: AppRoles.Client,
            marketingOptIn: true,
            lastVisitAt: DateTime.UtcNow.AddDays(-5));

        // Client 2 : inactif depuis 16 jours (éligible à la relance J+14)
        var clientInactif = await EnsureUserAsync(
            userManager,
            email: "mehdi.inactif@maoussoumbarber.com",
            password: "Client123!",
            fullName: "Mehdi Chraibi",
            phone: "0622222222",
            referralCode: "MEHDI2026",
            role: AppRoles.Client,
            marketingOptIn: true,
            lastVisitAt: DateTime.UtcNow.AddDays(-16));

        // Client 3 : nouveau client parrainé par Amine (en attente de 1re prestation validée)
        var clientParraine = await EnsureUserAsync(
            userManager,
            email: "omar.client@maoussoumbarber.com",
            password: "Client123!",
            fullName: "Omar Berrada",
            phone: "0633333333",
            referralCode: "OMAR2026",
            role: AppRoles.Client,
            marketingOptIn: true,
            lastVisitAt: null,
            referredByUserId: client4Sur5.Id);

        // 6. Historique fidélité et RDV pour les clients de démonstration
        if (!await context.Appointments.AnyAsync())
        {
            var now = DateTime.UtcNow;

            // 4 coupes terminées pour Amine (4/5 coupes)
            for (int i = 4; i >= 1; i--)
            {
                var start = now.Date.AddDays(-i * 7).AddHours(10);
                var appt = new Appointment
                {
                    ClientId = client4Sur5.Id,
                    BarberId = barber1.Id,
                    StartAt = start,
                    EndAt = start.AddMinutes(coupeService.DurationMinutes),
                    Type = i == 1 ? AppointmentType.WalkInQR : AppointmentType.Scheduled,
                    Status = AppointmentStatus.Termine,
                    ValidatedByBarberAt = start.AddMinutes(coupeService.DurationMinutes),
                    Notes = $"Coupe validée #{5 - i}",
                    CreatedAt = start.AddDays(-1)
                };
                appt.AppointmentServices.Add(new AppointmentService
                {
                    ServiceItemId = coupeService.Id,
                    UnitPrice = coupeService.Price
                });
                context.Appointments.Add(appt);
                await context.SaveChangesAsync();

                context.LoyaltyTransactions.Add(new LoyaltyTransaction
                {
                    ClientId = client4Sur5.Id,
                    AppointmentId = appt.Id,
                    Type = LoyaltyTransactionType.CutValidated,
                    CountDelta = 1,
                    Description = $"Coupe validée par {barber1.FullName} ({5 - i}/5)",
                    CreatedAt = appt.ValidatedByBarberAt!.Value
                });
            }

            // 1 visite il y a 16 jours pour Mehdi (client inactif J+16)
            var mehdiStart = now.Date.AddDays(-16).AddHours(15);
            var mehdiAppt = new Appointment
            {
                ClientId = clientInactif.Id,
                BarberId = barber2.Id,
                StartAt = mehdiStart,
                EndAt = mehdiStart.AddMinutes(forfaitService.DurationMinutes),
                Type = AppointmentType.Scheduled,
                Status = AppointmentStatus.Termine,
                ValidatedByBarberAt = mehdiStart.AddMinutes(forfaitService.DurationMinutes),
                Notes = "Dernière visite avant inactivité",
                CreatedAt = mehdiStart.AddDays(-2)
            };
            mehdiAppt.AppointmentServices.Add(new AppointmentService
            {
                ServiceItemId = forfaitService.Id,
                UnitPrice = forfaitService.Price
            });
            context.Appointments.Add(mehdiAppt);
            await context.SaveChangesAsync();

            context.LoyaltyTransactions.Add(new LoyaltyTransaction
            {
                ClientId = clientInactif.Id,
                AppointmentId = mehdiAppt.Id,
                Type = LoyaltyTransactionType.CutValidated,
                CountDelta = 1,
                Description = $"Prestation validée par {barber2.FullName}",
                CreatedAt = mehdiAppt.ValidatedByBarberAt!.Value
            });

            // 1 RDV en attente pour Omar (filleul d'Amine)
            var omarStart = now.Date.AddDays(1).AddHours(11);
            var omarAppt = new Appointment
            {
                ClientId = clientParraine.Id,
                BarberId = barber1.Id,
                StartAt = omarStart,
                EndAt = omarStart.AddMinutes(coupeService.DurationMinutes),
                Type = AppointmentType.WalkInQR,
                Status = AppointmentStatus.EnAttente,
                Notes = "Première visite (inscription via QR Code)",
                CreatedAt = now
            };
            omarAppt.AppointmentServices.Add(new AppointmentService
            {
                ServiceItemId = coupeService.Id,
                UnitPrice = coupeService.Price
            });
            context.Appointments.Add(omarAppt);

            await context.SaveChangesAsync();
        }

        // 7. Parrainage Pending entre Amine (parrain) et Omar (filleul)
        if (!await context.Referrals.AnyAsync(r => r.RefereeId == clientParraine.Id))
        {
            context.Referrals.Add(new Referral
            {
                ReferrerId = client4Sur5.Id,
                RefereeId = clientParraine.Id,
                Status = ReferralStatus.Pending,
                CreatedAt = DateTime.UtcNow.AddDays(-1)
            });
            await context.SaveChangesAsync();
        }
    }

    private static async Task<ApplicationUser> EnsureUserAsync(
        UserManager<ApplicationUser> userManager,
        string email,
        string password,
        string fullName,
        string phone,
        string referralCode,
        string role,
        bool marketingOptIn,
        DateTime? lastVisitAt = null,
        string? referredByUserId = null)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user == null)
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FullName = fullName,
                PhoneNumber = phone,
                ReferralCode = referralCode,
                MarketingOptIn = marketingOptIn,
                LastVisitAt = lastVisitAt,
                ReferredByUserId = referredByUserId,
                CreatedAt = DateTime.UtcNow
            };

            var createResult = await userManager.CreateAsync(user, password);
            if (!createResult.Succeeded)
            {
                var errors = string.Join(", ", createResult.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Échec création utilisateur seed {email}: {errors}");
            }
        }

        if (!await userManager.IsInRoleAsync(user, role))
        {
            await userManager.AddToRoleAsync(user, role);
        }

        return user;
    }
}
