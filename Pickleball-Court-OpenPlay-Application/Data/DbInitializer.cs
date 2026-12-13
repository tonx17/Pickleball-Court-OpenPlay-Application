using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Pickleball_Court_OpenPlay_Application.Models;

namespace Pickleball_Court_OpenPlay_Application.Data
{
    public static class DbInitializer
    {
        public static async Task InitializeAsync(IServiceProvider serviceProvider)
        {
            var context = serviceProvider.GetRequiredService<ApplicationDbContext>();
            var userManager = serviceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole>>();

            // Apply pending migrations automatically
            await context.Database.MigrateAsync();

            // 1. Seed Identity Roles
            string[] roles = { "Admin", "CourtOwner", "Organizer", "Player" };
            foreach (var role in roles)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    await roleManager.CreateAsync(new IdentityRole(role));
                }
            }

            // Skip if demo users already exist
            if (await userManager.Users.AnyAsync())
            {
                return;
            }

            // 2. Seed Demo Accounts for all 4 roles
            var admin = new ApplicationUser
            {
                UserName = "admin@picklehub.com",
                Email = "admin@picklehub.com",
                FullName = "System Administrator",
                PhoneNumber = "0917-000-0001",
                EmailConfirmed = true
            };
            await userManager.CreateAsync(admin, "Admin123!");
            await userManager.AddToRoleAsync(admin, "Admin");

            var owner = new ApplicationUser
            {
                UserName = "owner@picklehub.com",
                Email = "owner@picklehub.com",
                FullName = "Marco Reyes (Court Owner)",
                PhoneNumber = "0917-000-0002",
                EmailConfirmed = true
            };
            await userManager.CreateAsync(owner, "Owner123!");
            await userManager.AddToRoleAsync(owner, "CourtOwner");

            var organizer = new ApplicationUser
            {
                UserName = "organizer@picklehub.com",
                Email = "organizer@picklehub.com",
                FullName = "Clara Santos (Organizer)",
                PhoneNumber = "0917-000-0003",
                EmailConfirmed = true
            };
            await userManager.CreateAsync(organizer, "Org123!");
            await userManager.AddToRoleAsync(organizer, "Organizer");

            var player = new ApplicationUser
            {
                UserName = "player@picklehub.com",
                Email = "player@picklehub.com",
                FullName = "Alex Rivera (Player)",
                PhoneNumber = "0917-000-0004",
                SkillLevel = "Intermediate",
                EmailConfirmed = true
            };
            await userManager.CreateAsync(player, "Player123!");
            await userManager.AddToRoleAsync(player, "Player");

            // 3. Seed Sample Pickleball Courts
            var court1 = new Court
            {
                OwnerId = owner.Id,
                Name = "SmashPoint Indoor Court A",
                Location = "128 Katipunan Ave, Quezon City",
                CourtType = "Indoor",
                HourlyRate = 450.00m,
                OpenTime = new TimeSpan(6, 0, 0),
                CloseTime = new TimeSpan(22, 0, 0),
                AcceptedPaymentMethod = "Both",
                Description = "Pro-grade acrylic cushion surface with tournament LED lighting and spectator benches.",
                IsAvailable = true
            };

            var court2 = new Court
            {
                OwnerId = owner.Id,
                Name = "GreenCourt Open Air Arena",
                Location = "45 Commonwealth Sports Complex, QC",
                CourtType = "Outdoor",
                HourlyRate = 300.00m,
                OpenTime = new TimeSpan(6, 0, 0),
                CloseTime = new TimeSpan(21, 0, 0),
                AcceptedPaymentMethod = "Cash / On-site Payment",
                Description = "Covered outdoor pickleball court with windscreens and paddle rental counter.",
                IsAvailable = true
            };

            context.Courts.AddRange(court1, court2);
            await context.SaveChangesAsync();

            // 4. Seed Starter Open Play Session
            var starterSession = new OpenPlaySession
            {
                OrganizerId = organizer.Id,
                CourtId = court1.CourtId,
                Title = "Weekend Dink & Drive Open Play",
                SessionDate = DateTime.Today.AddDays(2),
                StartTime = new TimeSpan(18, 0, 0),
                EndTime = new TimeSpan(21, 0, 0),
                MaxSlots = 16,
                SkillLevel = "All Levels",
                ParticipationFee = 200.00m,
                AcceptedPaymentMethod = "Both",
                Notes = "Bring your own paddle. Balls provided. Rotation paddle-stack system.",
                Status = "Scheduled"
            };

            context.OpenPlaySessions.Add(starterSession);
            await context.SaveChangesAsync();
        }
    }
}
