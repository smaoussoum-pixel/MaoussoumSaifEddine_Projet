using MaoussoumSaifEddine_MVC.Entity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace MaoussoumSaifEddine_MVC.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Barber> Barbers => Set<Barber>();
    public DbSet<ServiceItem> ServiceItems => Set<ServiceItem>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<AppointmentService> AppointmentServices => Set<AppointmentService>();
    public DbSet<LoyaltyTransaction> LoyaltyTransactions => Set<LoyaltyTransaction>();
    public DbSet<Referral> Referrals => Set<Referral>();
    public DbSet<HairstyleGeneration> HairstyleGenerations => Set<HairstyleGeneration>();
    public DbSet<RetentionLog> RetentionLogs => Set<RetentionLog>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // 1. ApplicationUser
        builder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(u => u.FullName)
                .IsRequired()
                .HasMaxLength(120);

            entity.Property(u => u.PhoneNumber)
                .HasMaxLength(25);

            entity.Property(u => u.ReferralCode)
                .IsRequired()
                .HasMaxLength(20);

            entity.HasIndex(u => u.ReferralCode)
                .IsUnique();

            entity.HasOne(u => u.ReferredByUser)
                .WithMany(u => u.ReferredUsers)
                .HasForeignKey(u => u.ReferredByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // 2. Barber (1-1 avec ApplicationUser)
        builder.Entity<Barber>(entity =>
        {
            entity.ToTable("Barbers");
            entity.HasKey(b => b.Id);

            entity.Property(b => b.FullName)
                .IsRequired()
                .HasMaxLength(120);

            entity.Property(b => b.Specialty)
                .IsRequired()
                .HasMaxLength(150);

            entity.HasIndex(b => b.UserId)
                .IsUnique();

            entity.HasOne(b => b.User)
                .WithOne(u => u.BarberProfile)
                .HasForeignKey<Barber>(b => b.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // 3. ServiceItem
        builder.Entity<ServiceItem>(entity =>
        {
            entity.ToTable("ServiceItems");
            entity.HasKey(s => s.Id);

            entity.Property(s => s.Name)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(s => s.Description)
                .HasMaxLength(500);

            entity.Property(s => s.Price)
                .HasPrecision(10, 2);

            entity.HasIndex(s => s.Name)
                .IsUnique();
        });

        // 4. Appointment (1-N Client, 1-N Barber)
        builder.Entity<Appointment>(entity =>
        {
            entity.ToTable("Appointments", t =>
            {
                t.HasCheckConstraint("CK_Appointments_EndAfterStart", "[EndAt] > [StartAt]");
            });

            entity.HasKey(a => a.Id);

            entity.Property(a => a.Type)
                .HasConversion<string>()
                .HasMaxLength(30)
                .IsRequired();

            entity.Property(a => a.Status)
                .HasConversion<string>()
                .HasMaxLength(30)
                .IsRequired();

            entity.Property(a => a.Notes)
                .HasMaxLength(500);

            entity.HasOne(a => a.Client)
                .WithMany(u => u.ClientAppointments)
                .HasForeignKey(a => a.ClientId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(a => a.Barber)
                .WithMany(b => b.Appointments)
                .HasForeignKey(a => a.BarberId)
                .OnDelete(DeleteBehavior.Restrict);

            // Index pour vérifier rapidement les chevauchements de créneaux
            entity.HasIndex(a => new { a.BarberId, a.StartAt, a.EndAt });
            entity.HasIndex(a => new { a.ClientId, a.StartAt });
        });

        // 5. AppointmentService (Table de jointure N-N)
        builder.Entity<AppointmentService>(entity =>
        {
            entity.ToTable("AppointmentServices");
            entity.HasKey(x => new { x.AppointmentId, x.ServiceItemId });

            entity.Property(x => x.UnitPrice)
                .HasPrecision(10, 2);

            entity.HasOne(x => x.Appointment)
                .WithMany(a => a.AppointmentServices)
                .HasForeignKey(x => x.AppointmentId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(x => x.ServiceItem)
                .WithMany(s => s.AppointmentServices)
                .HasForeignKey(x => x.ServiceItemId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // 6. LoyaltyTransaction
        builder.Entity<LoyaltyTransaction>(entity =>
        {
            entity.ToTable("LoyaltyTransactions");
            entity.HasKey(lt => lt.Id);

            entity.Property(lt => lt.Type)
                .HasConversion<string>()
                .HasMaxLength(30)
                .IsRequired();

            entity.Property(lt => lt.Description)
                .IsRequired()
                .HasMaxLength(300);

            entity.HasOne(lt => lt.Client)
                .WithMany(u => u.LoyaltyTransactions)
                .HasForeignKey(lt => lt.ClientId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(lt => lt.Appointment)
                .WithMany(a => a.LoyaltyTransactions)
                .HasForeignKey(lt => lt.AppointmentId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(lt => new { lt.ClientId, lt.CreatedAt });
        });

        // 7. Referral (blocage auto-parrainage et doublons)
        builder.Entity<Referral>(entity =>
        {
            entity.ToTable("Referrals", t =>
            {
                t.HasCheckConstraint("CK_Referrals_NoSelfReferral", "[ReferrerId] <> [RefereeId]");
            });

            entity.HasKey(r => r.Id);

            entity.Property(r => r.Status)
                .HasConversion<string>()
                .HasMaxLength(30)
                .IsRequired();

            entity.HasOne(r => r.Referrer)
                .WithMany(u => u.ReferralsSent)
                .HasForeignKey(r => r.ReferrerId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.Referee)
                .WithMany(u => u.ReferralsReceived)
                .HasForeignKey(r => r.RefereeId)
                .OnDelete(DeleteBehavior.Restrict);

            // Un filleul ne peut être parrainé qu'une seule fois
            entity.HasIndex(r => r.RefereeId)
                .IsUnique();

            entity.HasIndex(r => new { r.ReferrerId, r.RefereeId })
                .IsUnique();
        });

        // 8. HairstyleGeneration
        builder.Entity<HairstyleGeneration>(entity =>
        {
            entity.ToTable("HairstyleGenerations");
            entity.HasKey(h => h.Id);

            entity.Property(h => h.SourceImagePath)
                .IsRequired()
                .HasMaxLength(300);

            entity.Property(h => h.FaceShape)
                .IsRequired()
                .HasMaxLength(60);

            entity.Property(h => h.RequestedStyle)
                .HasMaxLength(200);

            entity.Property(h => h.GeneratedSuggestionsJson)
                .IsRequired();

            entity.Property(h => h.ProviderUsed)
                .IsRequired()
                .HasMaxLength(80);

            entity.HasOne(h => h.Client)
                .WithMany(u => u.HairstyleGenerations)
                .HasForeignKey(h => h.ClientId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(h => new { h.ClientId, h.CreatedAt });
        });

        // 9. RetentionLog
        builder.Entity<RetentionLog>(entity =>
        {
            entity.ToTable("RetentionLogs");
            entity.HasKey(rl => rl.Id);

            entity.Property(rl => rl.Channel)
                .HasConversion<string>()
                .HasMaxLength(20)
                .IsRequired();

            entity.Property(rl => rl.Message)
                .IsRequired()
                .HasMaxLength(1000);

            entity.HasOne(rl => rl.Client)
                .WithMany(u => u.RetentionLogs)
                .HasForeignKey(rl => rl.ClientId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(rl => new { rl.ClientId, rl.SentAt });
        });
    }
}
