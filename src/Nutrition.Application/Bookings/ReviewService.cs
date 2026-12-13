using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Nutrition.Application.Common.Interfaces;
using Nutrition.Application.Common.Models;
using Nutrition.Domain.Entities;
using Nutrition.Domain.Enums;
using Nutrition.Domain.Exceptions;

namespace Nutrition.Application.Bookings;

public interface IReviewService
{
    Task<DoctorReviewDto> SubmitReviewAsync(Guid patientId, Guid bookingId, SubmitReviewRequest request, CancellationToken cancellationToken = default);
    Task<PagedResult<DoctorReviewDto>> GetDoctorReviewsAsync(Guid doctorId, int page, int pageSize, CancellationToken cancellationToken = default);
}

public sealed class ReviewService : IReviewService
{
    private readonly IAppDbContext _db;
    private readonly IIdentityAuthStore _identityStore;
    private readonly IClock _clock;
    private readonly IValidator<SubmitReviewRequest> _validator;

    public ReviewService(
        IAppDbContext db,
        IIdentityAuthStore identityStore,
        IClock clock,
        IValidator<SubmitReviewRequest> validator)
    {
        _db = db;
        _identityStore = identityStore;
        _clock = clock;
        _validator = validator;
    }

    public async Task<DoctorReviewDto> SubmitReviewAsync(
        Guid patientId,
        Guid bookingId,
        SubmitReviewRequest request,
        CancellationToken cancellationToken = default)
    {
        var validation = await _validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            var errors = validation.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
            throw DomainException.BadRequest("validation-error", "Invalid review submission.", errors);
        }

        var booking = await _db.Bookings
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == bookingId && b.PatientId == patientId, cancellationToken)
            ?? throw DomainException.NotFound("booking-not-found", "Booking was not found.");

        if (booking.Status != BookingStatus.Completed)
        {
            throw DomainException.Conflict(
                "review-requires-completed-session",
                "You can only rate a doctor after your session has been completed.");
        }

        var exists = await _db.DoctorReviews
            .AsNoTracking()
            .AnyAsync(r => r.BookingId == bookingId, cancellationToken);

        if (exists)
        {
            throw DomainException.Conflict("review-already-submitted", "You have already rated this session.");
        }

        var now = _clock.UtcNow;
        var review = new DoctorReview
        {
            Id = Guid.NewGuid(),
            BookingId = booking.Id,
            PatientId = patientId,
            DoctorId = booking.DoctorId,
            Rating = (byte)request.Rating,
            Comment = string.IsNullOrWhiteSpace(request.Comment) ? null : request.Comment.Trim(),
            CreatedAtUtc = now
        };

        _db.DoctorReviews.Add(review);

        var doctor = await _db.DoctorProfiles
            .FirstOrDefaultAsync(d => d.UserId == booking.DoctorId, cancellationToken);

        if (doctor is not null)
        {
            var existingRatings = await _db.DoctorReviews
                .AsNoTracking()
                .Where(r => r.DoctorId == booking.DoctorId)
                .Select(r => (int)r.Rating)
                .ToListAsync(cancellationToken);

            existingRatings.Add(request.Rating);
            doctor.ReviewCount = existingRatings.Count;
            doctor.AverageRating = Math.Round((decimal)existingRatings.Average(), 2, MidpointRounding.AwayFromZero);
            doctor.UpdatedAtUtc = now;
        }

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (BookingService.IsUniqueConstraintViolation(ex))
        {
            throw DomainException.Conflict("review-already-submitted", "You have already rated this session.");
        }

        var user = await _identityStore.FindByIdAsync(patientId, cancellationToken);
        var firstName = ExtractFirstName(user?.FullName);

        return new DoctorReviewDto(review.Id, review.BookingId, firstName, review.Rating, review.Comment, review.CreatedAtUtc);
    }

    public async Task<PagedResult<DoctorReviewDto>> GetDoctorReviewsAsync(
        Guid doctorId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var (safePage, safeSize) = PagedResult<DoctorReviewDto>.Normalize(page, pageSize);

        var query = _db.DoctorReviews
            .AsNoTracking()
            .Where(r => r.DoctorId == doctorId);

        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(r => r.CreatedAtUtc)
            .Skip((safePage - 1) * safeSize)
            .Take(safeSize)
            .ToListAsync(cancellationToken);

        if (rows.Count == 0)
        {
            return new PagedResult<DoctorReviewDto>([], safePage, safeSize, totalCount, false);
        }

        var users = await _identityStore.GetActiveUsersByIdsAsync(rows.Select(r => r.PatientId), cancellationToken);
        var items = rows.Select(r => new DoctorReviewDto(
            r.Id,
            r.BookingId,
            users.TryGetValue(r.PatientId, out var u) ? ExtractFirstName(u.FullName) : "Patient",
            r.Rating,
            r.Comment,
            r.CreatedAtUtc)).ToList();

        return new PagedResult<DoctorReviewDto>(items, safePage, safeSize, totalCount, safePage * safeSize < totalCount);
    }

    private static string ExtractFirstName(string? fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName)) return "Patient";
        return fullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];
    }
}
