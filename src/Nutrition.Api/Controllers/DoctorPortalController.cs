using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nutrition.Application.Bookings;
using Nutrition.Application.Common.Interfaces;
using Nutrition.Application.Common.Models;
using Nutrition.Application.Doctors;
using Nutrition.Application.Ledger;
using Nutrition.Domain.Enums;
using Nutrition.Domain.Exceptions;

namespace Nutrition.Api.Controllers;

[ApiController]
[Authorize(Roles = UserRoles.Doctor)]
[Route("api/v1/doctor")]
public sealed class DoctorPortalController : ControllerBase
{
    private readonly IDoctorProfileService _profileService;
    private readonly IDoctorSlotService _slotService;
    private readonly IDoctorBookingService _doctorBookingService;
    private readonly IBookingWorkspaceService _workspaceService;
    private readonly ILedgerQueryService _ledgerQueryService;
    private readonly ICurrentUserService _currentUser;

    public DoctorPortalController(
        IDoctorProfileService profileService,
        IDoctorSlotService slotService,
        IDoctorBookingService doctorBookingService,
        IBookingWorkspaceService workspaceService,
        ILedgerQueryService ledgerQueryService,
        ICurrentUserService currentUser)
    {
        _profileService = profileService;
        _slotService = slotService;
        _doctorBookingService = doctorBookingService;
        _workspaceService = workspaceService;
        _ledgerQueryService = ledgerQueryService;
        _currentUser = currentUser;
    }

    [HttpGet("profile")]
    [ProducesResponseType(typeof(MyDoctorProfileDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MyDoctorProfileDto>> GetProfile(CancellationToken cancellationToken)
    {
        var profile = await _profileService.GetMyProfileAsync(_currentUser.UserId!.Value, cancellationToken);
        return Ok(profile);
    }

    [HttpPut("profile")]
    [ProducesResponseType(typeof(MyDoctorProfileDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MyDoctorProfileDto>> UpdateProfile(
        [FromBody] UpdateDoctorProfileRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _profileService.UpdateMyProfileAsync(_currentUser.UserId!.Value, request, cancellationToken);
        return Ok(updated);
    }

    [HttpPut("avatar")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(MyDoctorProfileDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MyDoctorProfileDto>> UploadAvatar(
        IFormFile avatarFile,
        CancellationToken cancellationToken)
    {
        if (avatarFile is null || avatarFile.Length == 0)
        {
            throw DomainException.BadRequest("empty-file", "Avatar image file is required.");
        }

        await using var stream = avatarFile.OpenReadStream();
        var updated = await _profileService.UploadAvatarAsync(
            _currentUser.UserId!.Value,
            stream,
            avatarFile.FileName,
            cancellationToken);
        return Ok(updated);
    }

    [HttpPost("resubmit-verification")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(MyDoctorProfileDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MyDoctorProfileDto>> ResubmitVerification(
        [FromForm] string licenseNumber,
        IFormFile licenseFile,
        CancellationToken cancellationToken)
    {
        if (licenseFile is null || licenseFile.Length == 0)
        {
            throw DomainException.BadRequest("empty-file", "License document file is required.");
        }

        await using var stream = licenseFile.OpenReadStream();
        var updated = await _profileService.ResubmitVerificationAsync(
            _currentUser.UserId!.Value,
            licenseNumber,
            stream,
            licenseFile.FileName,
            cancellationToken);
        return Ok(updated);
    }

    [HttpGet("slots")]
    [ProducesResponseType(typeof(IReadOnlyList<DoctorSlotDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<DoctorSlotDto>>> GetMySlots(
        [FromQuery] DateTime? fromUtc,
        [FromQuery] DateTime? toUtc,
        CancellationToken cancellationToken)
    {
        var slots = await _slotService.GetMySlotsAsync(_currentUser.UserId!.Value, fromUtc, toUtc, cancellationToken);
        return Ok(slots);
    }

    [HttpPost("slots")]
    [ProducesResponseType(typeof(DoctorSlotDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<DoctorSlotDto>> CreateSlot(
        [FromBody] CreateSlotRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _slotService.CreateSlotAsync(_currentUser.UserId!.Value, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPost("slots/bulk")]
    [ProducesResponseType(typeof(IReadOnlyList<DoctorSlotDto>), StatusCodes.Status201Created)]
    public async Task<ActionResult<IReadOnlyList<DoctorSlotDto>>> CreateBulkSlots(
        [FromBody] CreateBulkSlotsRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _slotService.CreateBulkSlotsAsync(_currentUser.UserId!.Value, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpDelete("slots/{slotId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> CancelSlot(Guid slotId, CancellationToken cancellationToken)
    {
        await _slotService.CancelSlotAsync(_currentUser.UserId!.Value, slotId, cancellationToken);
        return NoContent();
    }

    [HttpGet("bookings")]
    [ProducesResponseType(typeof(PagedResult<BookingListItemDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<BookingListItemDto>>> GetBookings(
        [FromQuery] BookingStatus? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await _doctorBookingService.GetDoctorBookingsAsync(
            _currentUser.UserId!.Value, status, page, pageSize, cancellationToken);
        return Ok(result);
    }

    [HttpPut("bookings/{bookingId:guid}/meet-link")]
    [ProducesResponseType(typeof(BookingListItemDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<BookingListItemDto>> SetMeetLink(
        Guid bookingId,
        [FromBody] SetMeetLinkRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _doctorBookingService.SetGoogleMeetUrlAsync(
            _currentUser.UserId!.Value, bookingId, request, cancellationToken);
        return Ok(updated);
    }

    [HttpPost("bookings/{bookingId:guid}/complete")]
    [ProducesResponseType(typeof(BookingListItemDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<BookingListItemDto>> CompleteBooking(
        Guid bookingId,
        CancellationToken cancellationToken)
    {
        var updated = await _doctorBookingService.CompleteBookingAsync(
            _currentUser.UserId!.Value, bookingId, cancellationToken);
        return Ok(updated);
    }

    [HttpPost("bookings/{bookingId:guid}/cancel")]
    [ProducesResponseType(typeof(BookingListItemDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<BookingListItemDto>> CancelBooking(
        Guid bookingId,
        [FromBody] CancelBookingRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _doctorBookingService.CancelByDoctorAsync(
            _currentUser.UserId!.Value, bookingId, request, cancellationToken);
        return Ok(updated);
    }

    [HttpGet("earnings")]
    [ProducesResponseType(typeof(DoctorEarningsSummaryDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<DoctorEarningsSummaryDto>> GetEarnings(CancellationToken cancellationToken)
    {
        var summary = await _ledgerQueryService.GetDoctorEarningsAsync(_currentUser.UserId!.Value, cancellationToken);
        return Ok(summary);
    }

    [HttpGet("bookings/{bookingId:guid}/intake")]
    [ProducesResponseType(typeof(PatientIntakeSummaryDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<PatientIntakeSummaryDto>> GetPatientIntake(
        Guid bookingId,
        CancellationToken cancellationToken)
    {
        var intake = await _workspaceService.GetPatientIntakeForBookingAsync(
            _currentUser.UserId!.Value, bookingId, cancellationToken);
        return Ok(intake);
    }

    [HttpGet("bookings/{bookingId:guid}/diet-plan")]
    [ProducesResponseType(typeof(BookingDietPlanDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<BookingDietPlanDto?>> GetDietPlan(
        Guid bookingId,
        CancellationToken cancellationToken)
    {
        var plan = await _workspaceService.GetDietPlanAsync(
            _currentUser.UserId!.Value, UserRoles.Doctor, bookingId, cancellationToken);
        return Ok(plan);
    }

    [HttpPut("bookings/{bookingId:guid}/diet-plan")]
    [ProducesResponseType(typeof(BookingDietPlanDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<BookingDietPlanDto>> UpsertDietPlan(
        Guid bookingId,
        [FromBody] UpsertDietPlanRequest request,
        CancellationToken cancellationToken)
    {
        var plan = await _workspaceService.UpsertDietPlanAsync(
            _currentUser.UserId!.Value, bookingId, request, null, null, cancellationToken);
        return Ok(plan);
    }

    [HttpGet("bookings/{bookingId:guid}/messages")]
    [ProducesResponseType(typeof(BookingMessagesResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<BookingMessagesResponseDto>> GetMessages(
        Guid bookingId,
        CancellationToken cancellationToken)
    {
        var messages = await _workspaceService.GetMessagesAsync(
            _currentUser.UserId!.Value, UserRoles.Doctor, bookingId, cancellationToken);
        return Ok(messages);
    }

    [HttpPost("bookings/{bookingId:guid}/messages")]
    [ProducesResponseType(typeof(BookingMessageDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<BookingMessageDto>> SendMessage(
        Guid bookingId,
        [FromBody] SendBookingMessageRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _workspaceService.SendMessageAsync(
            _currentUser.UserId!.Value, UserRoles.Doctor, bookingId, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }
}
