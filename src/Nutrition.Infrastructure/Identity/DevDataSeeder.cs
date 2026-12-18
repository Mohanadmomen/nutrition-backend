using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NetTopologySuite.Geometries;
using Nutrition.Application.Files;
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
        var fileService = scope.ServiceProvider.GetService<IFileService>();

        var now = DateTime.UtcNow;

        // 1. Sample Patient (idempotent per dataset so existing DBs get missing profile/macros)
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
            if (!await db.WeightLogs.AnyAsync(w => w.PatientId == patient.Id, cancellationToken))
            {
                db.WeightLogs.AddRange(
                    new WeightLog { Id = Guid.NewGuid(), PatientId = patient.Id, WeightKg = 74.8m, LoggedAtUtc = now.AddDays(-28), Note = "البداية" },
                    new WeightLog { Id = Guid.NewGuid(), PatientId = patient.Id, WeightKg = 73.9m, LoggedAtUtc = now.AddDays(-21) },
                    new WeightLog { Id = Guid.NewGuid(), PatientId = patient.Id, WeightKg = 73.2m, LoggedAtUtc = now.AddDays(-14) },
                    new WeightLog { Id = Guid.NewGuid(), PatientId = patient.Id, WeightKg = 72.4m, LoggedAtUtc = now.AddDays(-7) },
                    new WeightLog { Id = Guid.NewGuid(), PatientId = patient.Id, WeightKg = 71.8m, LoggedAtUtc = now.AddHours(-3), Note = "وزن الصباح" });
            }

            if (!await db.WaterGoals.AnyAsync(w => w.PatientId == patient.Id, cancellationToken))
            {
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
            }

            if (!await db.WaterLogs.AnyAsync(w => w.PatientId == patient.Id, cancellationToken))
            {
                db.WaterLogs.AddRange(
                    new WaterLog { Id = Guid.NewGuid(), PatientId = patient.Id, AmountMl = 250, LoggedAtUtc = now.AddHours(-4) },
                    new WaterLog { Id = Guid.NewGuid(), PatientId = patient.Id, AmountMl = 500, LoggedAtUtc = now.AddHours(-1) });
            }

            if (!await db.MealLogs.AnyAsync(m => m.PatientId == patient.Id, cancellationToken))
            {
                db.MealLogs.AddRange(
                    new MealLog
                    {
                        Id = Guid.NewGuid(),
                        PatientId = patient.Id,
                        MealType = MealType.Breakfast,
                        Description = "شوفان باللبن والتوت وبذور الشيا",
                        EstimatedCalories = 340,
                        ProteinG = 18,
                        CarbsG = 46,
                        FatG = 9,
                        LoggedAtUtc = now.AddHours(-4)
                    },
                    new MealLog
                    {
                        Id = Guid.NewGuid(),
                        PatientId = patient.Id,
                        MealType = MealType.Lunch,
                        Description = "صدور دجاج مشوية مع سلطة خضراء وكينوا",
                        EstimatedCalories = 490,
                        ProteinG = 42,
                        CarbsG = 44,
                        FatG = 14,
                        LoggedAtUtc = now.AddHours(-1)
                    });
            }
            else
            {
                var unmacroedMeals = await db.MealLogs
                    .Where(m => m.PatientId == patient.Id && m.ProteinG == null)
                    .ToListAsync(cancellationToken);
                foreach (var meal in unmacroedMeals)
                {
                    if (meal.MealType == MealType.Breakfast)
                    {
                        meal.ProteinG = 18;
                        meal.CarbsG = 46;
                        meal.FatG = 9;
                    }
                    else
                    {
                        meal.ProteinG = 35;
                        meal.CarbsG = 40;
                        meal.FatG = 12;
                    }
                }
            }

            if (!await db.PatientHealthProfiles.AnyAsync(p => p.PatientId == patient.Id, cancellationToken))
            {
                db.PatientHealthProfiles.Add(new PatientHealthProfile
                {
                    PatientId = patient.Id,
                    HeightCm = 176m,
                    StartingWeightKg = 74.8m,
                    TargetWeightKg = 68.0m,
                    DailyCalorieTarget = 1950,
                    ProteinTargetG = 140,
                    CarbsTargetG = 200,
                    FatTargetG = 60,
                    GoalSummary = "Lose 6 kg",
                    Allergies = "None",
                    MedicalNotes = null,
                    UpdatedAtUtc = now
                });
            }

            if (!await db.NotificationLogs.AnyAsync(n => n.UserId == patient.Id, cancellationToken))
            {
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
        }

        // 2. Sample Approved Doctors + Portraits + Rolling 14-Day Future Availability Slots
        var doctorSpecs = new[]
        {
            ("د. سارة أحمد", "dr.sara@nutrition.eg", "Clinical Nutrition", "استشارية التغذية العلاجية ومتابعة السمنة والنحافة بخبرة 10 سنوات في القاهرة.", 450m, 45, "EG-CLN-1001", 4.85m, 12, ApprovalStatus.Approved, (string?)"dr_sara.jpg"),
            ("د. كريم عادل", "dr.karim@nutrition.eg", "Sports Nutrition", "أخصائي التغذية الرياضية وبناء الكتلة العضلية للرياضيين.", 550m, 60, "EG-SPT-2002", 4.70m, 8, ApprovalStatus.Approved, (string?)"dr_karim.jpg"),
            ("د. نادية سالم", "dr.nadia@nutrition.eg", "Weight Management", "أخصائية إنقاص الوزن الصحي وتغذية ما بعد الحمل.", 400m, 45, "EG-WGT-3003", 4.90m, 15, ApprovalStatus.Approved, (string?)"dr_nadia.jpg"),
            ("د. عمر طارق", "dr.pending@nutrition.eg", "Pediatric Nutrition", "أخصائي تغذية الأطفال والمراهقين (بانتظار مراجعة الإدارة).", 420m, 45, "EG-PED-4004", 0.00m, 0, ApprovalStatus.Pending, (string?)null)
        };

        foreach (var (name, email, specialty, bio, price, duration, licNum, rating, reviews, status, avatarFileName) in doctorSpecs)
        {
            var docUser = await EnsureUserAsync(userManager, name, email, "DoctorCairo2026!", UserRoles.Doctor, "ar", "Cairo", now);
            if (docUser is null) continue;

            var profile = await db.DoctorProfiles.FirstOrDefaultAsync(p => p.UserId == docUser.Id, cancellationToken);
            if (profile is null)
            {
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

                profile = new DoctorProfile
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
                };
                db.DoctorProfiles.Add(profile);
            }

            if (profile.AvatarFileId is null && avatarFileName is not null && fileService is not null)
            {
                var portraitPath = ResolveSeedAssetPath("doctors", avatarFileName);
                if (portraitPath is not null)
                {
                    await using var stream = File.OpenRead(portraitPath);
                    var storedAvatar = await fileService.UploadPrivateFileAsync(
                        docUser.Id,
                        FileCategory.DoctorAvatar,
                        stream,
                        avatarFileName,
                        cancellationToken);
                    profile.AvatarFileId = storedAvatar.Id;
                    profile.UpdatedAtUtc = now;
                }
            }

            if (profile.ApprovalStatus == ApprovalStatus.Approved)
            {
                var hasUpcomingSlots = await db.DoctorAvailabilitySlots.AnyAsync(
                    s => s.DoctorId == docUser.Id
                        && !s.IsCancelledByDoctor
                        && s.StartAtUtc > now.AddHours(1),
                    cancellationToken);

                if (!hasUpcomingSlots)
                {
                    var existingStarts = await db.DoctorAvailabilitySlots
                        .Where(s => s.DoctorId == docUser.Id && s.StartAtUtc >= now.Date)
                        .Select(s => s.StartAtUtc)
                        .ToHashSetAsync(cancellationToken);

                    // Seed 14 rolling days of Cairo afternoon/evening slots (12:00, 14:00, 16:00, 17:00 UTC = 14:00-19:00 Cairo)
                    for (var day = 1; day <= 14; day++)
                    {
                        foreach (var hourUtc in new[] { 12, 14, 16, 17 })
                        {
                            var startUtc = now.Date.AddDays(day).AddHours(hourUtc);
                            if (existingStarts.Contains(startUtc)) continue;

                            db.DoctorAvailabilitySlots.Add(new DoctorAvailabilitySlot
                            {
                                Id = Guid.NewGuid(),
                                DoctorId = docUser.Id,
                                StartAtUtc = startUtc,
                                EndAtUtc = startUtc.AddMinutes(profile.SessionDurationMinutes),
                                IsCancelledByDoctor = false,
                                CreatedAtUtc = now
                            });
                        }
                    }
                }
            }
        }

        // 3. Sample Cairo Healthy Restaurants + Macro-Counted Menu Items + Active Offers
        var restaurantSeeds = new[]
        {
            new
            {
                NameEn = "Green Bowl Maadi",
                NameAr = "جرين بول المعادي",
                DescriptionEn = "High-protein grain bowls, fresh cold-pressed juices, and macro-counted meals.",
                DescriptionAr = "أطباق غنية بالبروتين وعصائر طازجة ووجبات محسوبة السعرات.",
                CityArea = "Maadi",
                AddressLine = "Road 9, Maadi, Cairo",
                Lng = 31.2569,
                Lat = 29.9602,
                Phone = "01001112233",
                MenuItems = new[]
                {
                    ("Grilled Chicken Quinoa Bowl", "طبق دجاج مشوي بالكينوا", 490, 42, 44, 14, 225m),
                    ("Mediterranean Salmon Salad", "سلطة السالمون المتوسطية", 430, 36, 18, 22, 310m),
                },
                OfferTitleEn = "20% Off Protein Bowls",
                OfferTitleAr = "خصم 20% على أطباق البروتين",
                OfferLabel = "20% OFF",
            },
            new
            {
                NameEn = "Nile Greens Zamalek",
                NameAr = "نايل جرينز الزمالك",
                DescriptionEn = "Mediterranean salads, grilled salmon, and sugar-free healthy desserts.",
                DescriptionAr = "سلطات متوسطية وسالمون مشوي وحلويات صحية خالية من السكر.",
                CityArea = "Zamalek",
                AddressLine = "26th of July Corridor, Zamalek, Cairo",
                Lng = 31.2197,
                Lat = 30.0609,
                Phone = "01004445566",
                MenuItems = new[]
                {
                    ("Herb Steak & Sweet Potato", "ستيك بالأعشاب وبطاطا حلوة", 540, 45, 48, 16, 340m),
                    ("Greek Yogurt Berry Parfait", "بارفيه الزبادي اليوناني بالتوت", 260, 21, 28, 6, 135m),
                },
                OfferTitleEn = "Free Detox Juice with Any Salad",
                OfferTitleAr = "عصير ديتوكس مجاني مع أي سلطة",
                OfferLabel = "FREE JUICE",
            },
            new
            {
                NameEn = "Fresh Fit New Cairo",
                NameAr = "فريش فيت القاهرة الجديدة",
                DescriptionEn = "Balanced lunch boxes and keto-friendly wraps prepared fresh daily.",
                DescriptionAr = "وجبات غداء متوازنة وساندويتشات كيتو تُحضّر طازجة يومياً.",
                CityArea = "New Cairo",
                AddressLine = "90th Street, Fifth Settlement, New Cairo",
                Lng = 31.4913,
                Lat = 30.0074,
                Phone = "01007778899",
                MenuItems = new[]
                {
                    ("Keto Halloumi Avocado Wrap", "راب الحلوم والأفوكادو كيتو", 390, 24, 12, 26, 195m),
                    ("High-Protein Shish Tawook Box", "بوكس شيش طاووق عالي البروتين", 510, 48, 42, 15, 240m),
                },
                OfferTitleEn = "15% Off Weekly Meal Box",
                OfferTitleAr = "خصم 15% على بوكس الوجبات الأسبوعي",
                OfferLabel = "15% OFF",
            },
        };

        foreach (var seed in restaurantSeeds)
        {
            var restaurant = await db.Restaurants.FirstOrDefaultAsync(
                r => r.NameEn == seed.NameEn,
                cancellationToken);

            if (restaurant is null)
            {
                restaurant = new Restaurant
                {
                    Id = Guid.NewGuid(),
                    NameEn = seed.NameEn,
                    NameAr = seed.NameAr,
                    DescriptionEn = seed.DescriptionEn,
                    DescriptionAr = seed.DescriptionAr,
                    CityArea = seed.CityArea,
                    AddressLine = seed.AddressLine,
                    Location = new Point(seed.Lng, seed.Lat) { SRID = 4326 },
                    Phone = seed.Phone,
                    ApprovalStatus = ApprovalStatus.Approved,
                    IsActive = true,
                    CreatedAtUtc = now,
                    UpdatedAtUtc = now
                };
                db.Restaurants.Add(restaurant);
            }

            if (!await db.RestaurantMenuItems.AnyAsync(m => m.RestaurantId == restaurant.Id, cancellationToken))
            {
                foreach (var (nameEn, nameAr, cal, p, c, f, priceEgp) in seed.MenuItems)
                {
                    db.RestaurantMenuItems.Add(new RestaurantMenuItem
                    {
                        Id = Guid.NewGuid(),
                        RestaurantId = restaurant.Id,
                        NameEn = nameEn,
                        NameAr = nameAr,
                        Calories = cal,
                        ProteinG = p,
                        CarbsG = c,
                        FatG = f,
                        PriceEgp = priceEgp,
                        IsActive = true
                    });
                }
            }

            var offer = await db.RestaurantOffers.FirstOrDefaultAsync(
                o => o.RestaurantId == restaurant.Id,
                cancellationToken);

            if (offer is null)
            {
                db.RestaurantOffers.Add(new RestaurantOffer
                {
                    Id = Guid.NewGuid(),
                    RestaurantId = restaurant.Id,
                    TitleEn = seed.OfferTitleEn,
                    TitleAr = seed.OfferTitleAr,
                    DiscountLabel = seed.OfferLabel,
                    StartsAtUtc = now.AddDays(-1),
                    EndsAtUtc = now.AddDays(30),
                    ApprovalStatus = ApprovalStatus.Approved,
                    IsActive = true,
                    CreatedAtUtc = now,
                    UpdatedAtUtc = now
                });
            }
            else if (offer.EndsAtUtc < now.AddDays(2))
            {
                offer.StartsAtUtc = now.AddDays(-1);
                offer.EndsAtUtc = now.AddDays(30);
                offer.IsActive = true;
                offer.ApprovalStatus = ApprovalStatus.Approved;
                offer.UpdatedAtUtc = now;
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static string? ResolveSeedAssetPath(string subfolder, string fileName)
    {
        var baseDirCandidate = Path.Combine(AppContext.BaseDirectory, "SeedAssets", subfolder, fileName);
        if (File.Exists(baseDirCandidate)) return baseDirCandidate;

        var cwdCandidate = Path.Combine(Directory.GetCurrentDirectory(), "SeedAssets", subfolder, fileName);
        return File.Exists(cwdCandidate) ? cwdCandidate : null;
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
