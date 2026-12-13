using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NetTopologySuite.Geometries;
using Nutrition.Domain.Entities;
using Nutrition.Domain.Enums;
using Nutrition.Infrastructure.Persistence;

namespace Nutrition.Infrastructure.Identity;

public static class DevDataSeeder
{
    public static async Task SeedSampleDataAsync(IServiceProvider serviceProvider, CancellationToken cancellationToken = default)
    {
        using var scope = serviceProvider.CreateScope();
        var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        if (!config.GetValue("SeedSampleData", false))
        {
            return;
        }

        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();

        // Idempotent guard: if sample doctors already exist, skip.
        if (await userManager.FindByEmailAsync("dr.sara@nutrition.eg") is not null)
        {
            return;
        }

        var now = DateTime.UtcNow;

        // 1. Sample Patient (with weight chart history, water, meals, and welcome notification)
        var patient = await EnsureUserAsync(
            userManager,
            "منى حسن",
            "patient@nutrition.eg",
            "PatientCairo2026!",
            UserRoles.Patient,
            "ar",
            "Maadi",
            now);

        if (patient is not null)
        {
            db.WeightLogs.AddRange(
                new WeightLog { Id = Guid.NewGuid(), PatientId = patient.Id, WeightKg = 74.8m, LoggedAtUtc = now.AddDays(-28), Note = "البداية" },
                new WeightLog { Id = Guid.NewGuid(), PatientId = patient.Id, WeightKg = 73.9m, LoggedAtUtc = now.AddDays(-21) },
                new WeightLog { Id = Guid.NewGuid(), PatientId = patient.Id, WeightKg = 73.2m, LoggedAtUtc = now.AddDays(-14) },
                new WeightLog { Id = Guid.NewGuid(), PatientId = patient.Id, WeightKg = 72.4m, LoggedAtUtc = now.AddDays(-7) },
                new WeightLog { Id = Guid.NewGuid(), PatientId = patient.Id, WeightKg = 71.8m, LoggedAtUtc = now.AddHours(-3), Note = "وزن الصباح" });

            db.WaterGoals.Add(new WaterGoal
            {
                PatientId = patient.Id,
                DailyTargetMl = 2500,
                ReminderEnabled = true,
                ReminderIntervalMinutes = 120,
                QuietHoursStartLocal = new TimeOnly(22, 0),
                QuietHoursEndLocal = new TimeOnly(8, 0),
                UpdatedAtUtc = now
            });

            db.WaterLogs.AddRange(
                new WaterLog { Id = Guid.NewGuid(), PatientId = patient.Id, AmountMl = 250, LoggedAtUtc = now.AddHours(-4) },
                new WaterLog { Id = Guid.NewGuid(), PatientId = patient.Id, AmountMl = 500, LoggedAtUtc = now.AddHours(-1) });

            db.MealLogs.AddRange(
                new MealLog { Id = Guid.NewGuid(), PatientId = patient.Id, MealType = MealType.Breakfast, Description = "شوفان باللبن والتوت وبذور الشيا", EstimatedCalories = 340, LoggedAtUtc = now.AddHours(-4) },
                new MealLog { Id = Guid.NewGuid(), PatientId = patient.Id, MealType = MealType.Lunch, Description = "صدور دجاج مشوية مع سلطة خضراء وكينوا", EstimatedCalories = 490, LoggedAtUtc = now.AddHours(-1) });

            db.NotificationLogs.Add(new NotificationLog
            {
                Id = Guid.NewGuid(),
                UserId = patient.Id,
                Type = "Welcome",
                TitleEn = "Welcome to Nourish Egypt",
                TitleAr = "أهلاً بك في نوريش مصر",
                BodyEn = "Browse verified nutritionists, book your first session, and track your daily health goals.",
                BodyAr = "تصفح أخصائيي التغذية المعتمدين، احجز جلستك الأولى، وتابع أهدافك الصحية اليومية.",
                IsRead = false,
                CreatedAtUtc = now
            });
        }

        // 2. Sample Approved Doctors + Future Availability Slots
        var doctorSpecs = new[]
        {
            ("د. سارة أحمد", "dr.sara@nutrition.eg", "Clinical Nutrition", "استشارية التغذية العلاجية ومتابعة السمنة والنحافة بخبرة 10 سنوات في القاهرة.", 450m, 45, "EG-CLN-1001", 4.85m, 12, ApprovalStatus.Approved),
            ("د. كريم عادل", "dr.karim@nutrition.eg", "Sports Nutrition", "أخصائي التغذية الرياضية وبناء الكتلة العضلية للرياضيين.", 550m, 60, "EG-SPT-2002", 4.70m, 8, ApprovalStatus.Approved),
            ("د. نادية سالم", "dr.nadia@nutrition.eg", "Weight Management", "أخصائية إنقاص الوزن الصحي وتغذية ما بعد الحمل.", 400m, 45, "EG-WGT-3003", 4.90m, 15, ApprovalStatus.Approved),
            ("د. عمر طارق", "dr.pending@nutrition.eg", "Pediatric Nutrition", "أخصائي تغذية الأطفال والمراهقين (بانتظار مراجعة الإدارة).", 420m, 45, "EG-PED-4004", 0.00m, 0, ApprovalStatus.Pending)
        };

        foreach (var (name, email, specialty, bio, price, duration, licNum, rating, reviews, status) in doctorSpecs)
        {
            var docUser = await EnsureUserAsync(userManager, name, email, "DoctorCairo2026!", UserRoles.Doctor, "ar", "Cairo", now);
            if (docUser is null) continue;

            var licFile = new StoredFile
            {
                Id = Guid.NewGuid(),
                OwnerUserId = docUser.Id,
                Category = FileCategory.DoctorLicense,
                OriginalFileName = $"{licNum}.pdf",
                RelativePath = $"Seed/{licNum}.pdf",
                ContentType = "application/pdf",
                SizeBytes = 1024,
                Sha256Hash = new string('A', 64),
                IsDeleted = false,
                CreatedAtUtc = now
            };
            db.StoredFiles.Add(licFile);

            db.DoctorProfiles.Add(new DoctorProfile
            {
                UserId = docUser.Id,
                Specialty = specialty,
                Bio = bio,
                SessionPriceEgp = price,
                SessionDurationMinutes = duration,
                LicenseNumber = licNum,
                LicenseFileId = licFile.Id,
                ApprovalStatus = status,
                ApprovedAtUtc = status == ApprovalStatus.Approved ? now : null,
                AverageRating = rating,
                ReviewCount = reviews,
                UpdatedAtUtc = now
            });

            if (status == ApprovalStatus.Approved)
            {
                // Seed 6 upcoming slots across the next 3 days (Cairo afternoon/evening = 14:00 & 17:00 UTC)
                for (var day = 1; day <= 3; day++)
                {
                    foreach (var hourUtc in new[] { 14, 17 })
                    {
                        var startUtc = now.Date.AddDays(day).AddHours(hourUtc);
                        db.DoctorAvailabilitySlots.Add(new DoctorAvailabilitySlot
                        {
                            Id = Guid.NewGuid(),
                            DoctorId = docUser.Id,
                            StartAtUtc = startUtc,
                            EndAtUtc = startUtc.AddMinutes(duration),
                            IsCancelledByDoctor = false,
                            CreatedAtUtc = now
                        });
                    }
                }
            }
        }

        // 3. Sample Cairo Healthy Restaurants + Active Approved Offers
        if (!await db.Restaurants.AnyAsync(cancellationToken))
        {
            var r1 = new Restaurant
            {
                Id = Guid.NewGuid(),
                NameEn = "Green Bowl Maadi",
                NameAr = "جرين بول المعادي",
                DescriptionEn = "High-protein grain bowls, fresh cold-pressed juices, and macro-counted meals.",
                DescriptionAr = "أطباق غنية بالبروتين وعصائر طازجة ووجبات محسوبة السعرات.",
                CityArea = "Maadi",
                AddressLine = "Road 9, Maadi, Cairo",
                Location = new Point(31.2569, 29.9602) { SRID = 4326 },
                Phone = "01001112233",
                ApprovalStatus = ApprovalStatus.Approved,
                IsActive = true,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };

            var r2 = new Restaurant
            {
                Id = Guid.NewGuid(),
                NameEn = "Nile Greens Zamalek",
                NameAr = "نايل جرينز الزمالك",
                DescriptionEn = "Mediterranean salads, grilled salmon, and sugar-free healthy desserts.",
                DescriptionAr = "سلطات متوسطية وسالمون مشوي وحلويات صحية خالية من السكر.",
                CityArea = "Zamalek",
                AddressLine = "26th of July Corridor, Zamalek, Cairo",
                Location = new Point(31.2197, 30.0609) { SRID = 4326 },
                Phone = "01004445566",
                ApprovalStatus = ApprovalStatus.Approved,
                IsActive = true,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };

            var r3 = new Restaurant
            {
                Id = Guid.NewGuid(),
                NameEn = "Fresh Fit New Cairo",
                NameAr = "فريش فيت القاهرة الجديدة",
                DescriptionEn = "Balanced lunch boxes and keto-friendly wraps prepared fresh daily.",
                DescriptionAr = "وجبات غداء متوازنة وساندويتشات كيتو تُحضّر طازجة يومياً.",
                CityArea = "New Cairo",
                AddressLine = "90th Street, Fifth Settlement, New Cairo",
                Location = new Point(31.4913, 30.0074) { SRID = 4326 },
                Phone = "01007778899",
                ApprovalStatus = ApprovalStatus.Approved,
                IsActive = true,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };

            db.Restaurants.AddRange(r1, r2, r3);

            db.RestaurantOffers.AddRange(
                new RestaurantOffer
                {
                    Id = Guid.NewGuid(),
                    RestaurantId = r1.Id,
                    TitleEn = "20% Off Protein Bowls",
                    TitleAr = "خصم 20% على أطباق البروتين",
                    DiscountLabel = "20% OFF",
                    StartsAtUtc = now.AddDays(-1),
                    EndsAtUtc = now.AddDays(30),
                    ApprovalStatus = ApprovalStatus.Approved,
                    IsActive = true,
                    CreatedAtUtc = now,
                    UpdatedAtUtc = now
                },
                new RestaurantOffer
                {
                    Id = Guid.NewGuid(),
                    RestaurantId = r2.Id,
                    TitleEn = "Free Detox Juice with Any Salad",
                    TitleAr = "عصير ديتوكس مجاني مع أي سلطة",
                    DiscountLabel = "FREE JUICE",
                    StartsAtUtc = now.AddDays(-1),
                    EndsAtUtc = now.AddDays(30),
                    ApprovalStatus = ApprovalStatus.Approved,
                    IsActive = true,
                    CreatedAtUtc = now,
                    UpdatedAtUtc = now
                },
                new RestaurantOffer
                {
                    Id = Guid.NewGuid(),
                    RestaurantId = r3.Id,
                    TitleEn = "15% Off Weekly Meal Box",
                    TitleAr = "خصم 15% على بوكس الوجبات الأسبوعي",
                    DiscountLabel = "15% OFF",
                    StartsAtUtc = now.AddDays(-1),
                    EndsAtUtc = now.AddDays(30),
                    ApprovalStatus = ApprovalStatus.Approved,
                    IsActive = true,
                    CreatedAtUtc = now,
                    UpdatedAtUtc = now
                });
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task<AppUser?> EnsureUserAsync(
        UserManager<AppUser> userManager,
        string fullName,
        string email,
        string password,
        string role,
        string locale,
        string cityArea,
        DateTime createdAtUtc)
    {
        var existing = await userManager.FindByEmailAsync(email);
        if (existing is not null) return existing;

        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = fullName,
            PreferredLocale = locale,
            CityArea = cityArea,
            IsActive = true,
            IsDeleted = false,
            CreatedAtUtc = createdAtUtc
        };

        var created = await userManager.CreateAsync(user, password);
        if (!created.Succeeded) return null;

        await userManager.AddToRoleAsync(user, role);
        return user;
    }
}
