using Microsoft.EntityFrameworkCore;
using Nutrition.Application.Common.Interfaces;
using Nutrition.Application.Files;
using Nutrition.Domain.Entities;
using Nutrition.Domain.Enums;
using Nutrition.Domain.Exceptions;

namespace Nutrition.Application.Bookings;

public interface IBookingWorkspaceService
{
    Task<BookingDietPlanDto?> GetDietPlanAsync(Guid userId, string role, Guid bookingId, CancellationToken cancellationToken = default);
    Task<BookingDietPlanDto> UpsertDietPlanAsync(
        Guid doctorId,
        Guid bookingId,
        UpsertDietPlanRequest request,
        Stream? pdfStream = null,
        string? pdfFileName = null,
        CancellationToken cancellationToken = default);
    Task<PatientIntakeSummaryDto> GetPatientIntakeForBookingAsync(Guid doctorId, Guid bookingId, CancellationToken cancellationToken = default);
    Task<BookingMessagesResponseDto> GetMessagesAsync(Guid userId, string role, Guid bookingId, CancellationToken cancellationToken = default);
    Task<BookingMessageDto> SendMessageAsync(Guid userId, string role, Guid bookingId, SendBookingMessageRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PatientChatSummaryDto>> GetPatientChatsAsync(Guid patientId, CancellationToken cancellationToken = default);
}

public sealed class BookingWorkspaceService : IBookingWorkspaceService
{
    private readonly IAppDbContext _db;
    private readonly IIdentityAuthStore _identityStore;
    private readonly IFileService _fileService;
    private readonly IClock _clock;

    public BookingWorkspaceService(
        IAppDbContext db,
        IIdentityAuthStore identityStore,
        IFileService fileService,
        IClock clock)
    {
        _db = db;
        _identityStore = identityStore;
        _fileService = fileService;
        _clock = clock;
    }

    public async Task<BookingDietPlanDto?> GetDietPlanAsync(
        Guid userId,
        string role,
        Guid bookingId,
        CancellationToken cancellationToken = default)
    {
        await EnsureAuthorizedBookingAsync(userId, role, bookingId, cancellationToken);

        var plan = await _db.BookingDietPlans
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.BookingId == bookingId, cancellationToken);

        return plan is null ? null : MapDietPlan(plan);
    }

    public async Task<BookingDietPlanDto> UpsertDietPlanAsync(
        Guid doctorId,
        Guid bookingId,
        UpsertDietPlanRequest request,
        Stream? pdfStream = null,
        string? pdfFileName = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Title) || request.Title.Trim().Length < 3)
        {
            throw DomainException.BadRequest("invalid-plan-title", "Diet plan title must be at least 3 characters.");
        }

        if (request.DailyCalorieTarget is < 800 or > 6000)
        {
            throw DomainException.BadRequest("invalid-calorie-target", "Daily calorie target must be between 800 and 6000.");
        }

        if (request.ProteinTargetG is < 20 or > 400)
        {
            throw DomainException.BadRequest("invalid-protein-target", "Protein target must be between 20 and 400 g.");
        }

        if (request.WaterTargetMl is < 500 or > 8000)
        {
            throw DomainException.BadRequest("invalid-water-target", "Water target must be between 500 and 8000 ml.");
        }

        var booking = await EnsureAuthorizedBookingAsync(doctorId, UserRoles.Doctor, bookingId, cancellationToken);
        if (booking.Status is not (BookingStatus.Confirmed or BookingStatus.Completed))
        {
            throw DomainException.Conflict("booking-not-active", "Diet plans can only be attached to confirmed or completed sessions.");
        }

        Guid? uploadedPdfId = null;
        if (pdfStream is not null && !string.IsNullOrWhiteSpace(pdfFileName))
        {
            var stored = await _fileService.UploadPrivateFileAsync(
                doctorId, FileCategory.DietPlanPdf, pdfStream, pdfFileName, cancellationToken);
            uploadedPdfId = stored.Id;
        }

        var now = _clock.UtcNow;
        var plan = await _db.BookingDietPlans
            .FirstOrDefaultAsync(p => p.BookingId == bookingId, cancellationToken);

        if (plan is null)
        {
            plan = new BookingDietPlan
            {
                Id = Guid.NewGuid(),
                BookingId = bookingId,
                DoctorId = booking.DoctorId,
                PatientId = booking.PatientId,
                Title = request.Title.Trim(),
                DailyCalorieTarget = request.DailyCalorieTarget,
                ProteinTargetG = request.ProteinTargetG,
                WaterTargetMl = request.WaterTargetMl,
                Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
                PdfFileId = uploadedPdfId,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };
            _db.BookingDietPlans.Add(plan);
        }
        else
        {
            plan.Title = request.Title.Trim();
            plan.DailyCalorieTarget = request.DailyCalorieTarget;
            plan.ProteinTargetG = request.ProteinTargetG;
            plan.WaterTargetMl = request.WaterTargetMl;
            plan.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
            if (uploadedPdfId.HasValue)
            {
                plan.PdfFileId = uploadedPdfId;
            }
            plan.UpdatedAtUtc = now;
        }

        await _db.SaveChangesAsync(cancellationToken);
        return MapDietPlan(plan);
    }

    public async Task<PatientIntakeSummaryDto> GetPatientIntakeForBookingAsync(
        Guid doctorId,
        Guid bookingId,
        CancellationToken cancellationToken = default)
    {
        var booking = await EnsureAuthorizedBookingAsync(doctorId, UserRoles.Doctor, bookingId, cancellationToken);
        var user = await _identityStore.FindByIdAsync(booking.PatientId, cancellationToken);

        var profile = await _db.PatientHealthProfiles
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.PatientId == booking.PatientId, cancellationToken);

        var latestWeight = await _db.WeightLogs
            .AsNoTracking()
            .Where(w => w.PatientId == booking.PatientId)
            .OrderByDescending(w => w.LoggedAtUtc)
            .Select(w => (decimal?)w.WeightKg)
            .FirstOrDefaultAsync(cancellationToken);

        return new PatientIntakeSummaryDto(
            user?.FullName ?? "Patient",
            profile?.HeightCm,
            latestWeight ?? profile?.StartingWeightKg,
            profile?.TargetWeightKg,
            profile?.DailyCalorieTarget ?? 1950,
            profile?.GoalSummary,
            profile?.Allergies,
            profile?.MedicalNotes);
    }

    public async Task<BookingMessagesResponseDto> GetMessagesAsync(
        Guid userId,
        string role,
        Guid bookingId,
        CancellationToken cancellationToken = default)
    {
        var booking = await EnsureAuthorizedBookingAsync(userId, role, bookingId, cancellationToken);
        var (canSend, daysRemaining) = ComputeFollowUpWindow(booking, _clock.UtcNow);

        var messages = await _db.BookingMessages
            .AsNoTracking()
            .Where(m => m.BookingId == bookingId)
            .OrderBy(m => m.CreatedAtUtc)
            .Select(m => new BookingMessageDto(
                m.Id,
                m.BookingId,
                m.SenderUserId,
                m.SenderRole,
                m.SenderName,
                m.Body,
                m.CreatedAtUtc))
            .ToListAsync(cancellationToken);

        return new BookingMessagesResponseDto(canSend, daysRemaining, messages);
    }

    public async Task<BookingMessageDto> SendMessageAsync(
        Guid userId,
        string role,
        Guid bookingId,
        SendBookingMessageRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Body) || request.Body.Trim().Length > 1000)
        {
            throw DomainException.BadRequest("invalid-message", "Message must be between 1 and 1000 characters.");
        }

        var booking = await EnsureAuthorizedBookingAsync(userId, role, bookingId, cancellationToken);
        var now = _clock.UtcNow;
        var (canSend, _) = ComputeFollowUpWindow(booking, now);

        if (!canSend)
        {
            throw DomainException.Conflict("followup-window-closed", "The 7-day follow-up Q&A window is closed for this booking.");
        }

        var user = await _identityStore.FindByIdAsync(userId, cancellationToken);
        var entity = new BookingMessage
        {
            Id = Guid.NewGuid(),
            BookingId = bookingId,
            SenderUserId = userId,
            SenderRole = role,
            SenderName = user?.FullName ?? role,
            Body = request.Body.Trim(),
            CreatedAtUtc = now
        };

        _db.BookingMessages.Add(entity);
        await _db.SaveChangesAsync(cancellationToken);

        return new BookingMessageDto(
            entity.Id,
            entity.BookingId,
            entity.SenderUserId,
            entity.SenderRole,
            entity.SenderName,
            entity.Body,
            entity.CreatedAtUtc);
    }

    public async Task<IReadOnlyList<PatientChatSummaryDto>> GetPatientChatsAsync(
        Guid patientId,
        CancellationToken cancellationToken = default)
    {
        var bookings = await _db.Bookings
            .AsNoTracking()
            .Where(b => b.PatientId == patientId
                        && (b.Status == BookingStatus.Confirmed
                            || b.Status == BookingStatus.Completed
                            || _db.BookingMessages.Any(m => m.BookingId == b.Id)))
            .OrderByDescending(b => b.SessionStartAtUtc)
            .Take(50)
            .ToListAsync(cancellationToken);

        if (bookings.Count == 0)
        {
            return [];
        }

        var bookingIds = bookings.Select(b => b.Id).ToList();
        var doctorIds = bookings.Select(b => b.DoctorId).Distinct().ToList();

        var doctors = await _identityStore.GetActiveUsersByIdsAsync(doctorIds, cancellationToken);
        var profiles = await _db.DoctorProfiles
            .AsNoTracking()
            .Where(d => doctorIds.Contains(d.UserId))
            .ToDictionaryAsync(d => d.UserId, cancellationToken);

        var allMessages = await _db.BookingMessages
            .AsNoTracking()
            .Where(m => bookingIds.Contains(m.BookingId))
            .OrderByDescending(m => m.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        var messageLookup = allMessages
            .GroupBy(m => m.BookingId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var now = _clock.UtcNow;

        return bookings
            .Select(b =>
            {
                var (canSend, daysRemaining) = ComputeFollowUpWindow(b, now);
                doctors.TryGetValue(b.DoctorId, out var docUser);
                profiles.TryGetValue(b.DoctorId, out var docProfile);
                messageLookup.TryGetValue(b.Id, out var threadMsgs);
                var latest = threadMsgs?.FirstOrDefault();

                return new PatientChatSummaryDto(
                    b.Id,
                    b.BookingReference,
                    b.DoctorId,
                    docUser?.FullName ?? "Doctor",
                    docProfile?.Specialty ?? string.Empty,
                    docProfile?.AvatarFileId.HasValue == true
                        ? $"/api/v1/files/{docProfile.AvatarFileId.Value}"
                        : null,
                    b.Status.ToString(),
                    canSend,
                    daysRemaining,
                    latest?.Body,
                    latest?.CreatedAtUtc,
                    threadMsgs?.Count ?? 0);
            })
            .OrderByDescending(c => c.LastMessageAtUtc ?? DateTime.MinValue)
            .ThenByDescending(c => c.CanSend)
            .ToList();
    }

    private async Task<Booking> EnsureAuthorizedBookingAsync(
        Guid userId,
        string role,
        Guid bookingId,
        CancellationToken cancellationToken)
    {
        var booking = await _db.Bookings
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == bookingId, cancellationToken)
            ?? throw DomainException.NotFound("booking-not-found", "Booking was not found.");

        var isPatientOwner = string.Equals(role, UserRoles.Patient, StringComparison.OrdinalIgnoreCase) && booking.PatientId == userId;
        var isDoctorOwner = string.Equals(role, UserRoles.Doctor, StringComparison.OrdinalIgnoreCase) && booking.DoctorId == userId;
        var isAdmin = string.Equals(role, UserRoles.Admin, StringComparison.OrdinalIgnoreCase);

        if (!isPatientOwner && !isDoctorOwner && !isAdmin)
        {
            throw DomainException.Forbidden("booking-access-denied", "You do not have permission to access this booking.");
        }

        return booking;
    }

    private static (bool CanSend, int DaysRemaining) ComputeFollowUpWindow(Booking booking, DateTime nowUtc)
    {
        if (booking.Status is not (BookingStatus.Confirmed or BookingStatus.Completed))
        {
            return (false, 0);
        }

        var windowEnd = booking.SessionEndAtUtc.AddDays(7);
        if (nowUtc > windowEnd)
        {
            return (false, 0);
        }

        if (nowUtc < booking.SessionEndAtUtc)
        {
            return (true, 7);
        }

        var remaining = (int)Math.Ceiling((windowEnd - nowUtc).TotalDays);
        return (true, Math.Clamp(remaining, 1, 7));
    }

    private static BookingDietPlanDto MapDietPlan(BookingDietPlan plan) =>
        new(
            plan.Id,
            plan.BookingId,
            plan.Title,
            plan.DailyCalorieTarget,
            plan.ProteinTargetG,
            plan.WaterTargetMl,
            plan.Notes,
            plan.PdfFileId.HasValue ? $"/api/v1/files/{plan.PdfFileId.Value}" : null,
            plan.UpdatedAtUtc);
}
