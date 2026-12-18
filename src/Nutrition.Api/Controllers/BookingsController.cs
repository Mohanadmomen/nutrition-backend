using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Nutrition.Application.Bookings;
using Nutrition.Application.Common.Interfaces;
using Nutrition.Application.Common.Models;
using Nutrition.Application.Payments;
using Nutrition.Domain.Enums;
using Nutrition.Domain.Exceptions;

namespace Nutrition.Api.Controllers;

[ApiController]
[Authorize(Roles = UserRoles.Patient)]
[Route("api/v1/bookings")]
public sealed class BookingsController : ControllerBase
{
    private readonly IBookingService _bookingService;
    private readonly IBookingWorkspaceService _workspaceService;
    private readonly IManualPaymentService _paymentService;
    private readonly IReviewService _reviewService;
    private readonly ICurrentUserService _currentUser;

    public BookingsController(
        IBookingService bookingService,
        IBookingWorkspaceService workspaceService,
        IManualPaymentService paymentService,
        IReviewService reviewService,
        ICurrentUserService currentUser)
    {
        _bookingService = bookingService;
        _workspaceService = workspaceService;
        _paymentService = paymentService;
        _reviewService = reviewService;
        _currentUser = currentUser;
    }

    [HttpPost("hold")]
    [EnableRateLimiting("booking-hold")]
    [ProducesResponseType(typeof(BookingDetailDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<BookingDetailDto>> HoldSlot(
        [FromBody] HoldSlotRequest request,
        CancellationToken cancellationToken)
    {
        var detail = await _bookingService.CreateHoldAsync(_currentUser.UserId!.Value, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, detail);
    }

    [HttpGet("my")]
    [ProducesResponseType(typeof(PagedResult<BookingListItemDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<BookingListItemDto>>> GetMyBookings(
        [FromQuery] BookingStatus? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await _bookingService.GetMyBookingsAsync(
            _currentUser.UserId!.Value,
            status,
            page,
            pageSize,
            cancellationToken);
        return Ok(result);
    }

    [HttpGet("chats")]
    [ProducesResponseType(typeof(IReadOnlyList<PatientChatSummaryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PatientChatSummaryDto>>> GetMyChats(
        CancellationToken cancellationToken)
    {
        var chats = await _workspaceService.GetPatientChatsAsync(_currentUser.UserId!.Value, cancellationToken);
        return Ok(chats);
    }

    [HttpGet("payments")]
    [ProducesResponseType(typeof(IReadOnlyList<PatientPaymentTrackItemDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PatientPaymentTrackItemDto>>> GetMyPayments(
        CancellationToken cancellationToken)
    {
        var payments = await _bookingService.GetMyPaymentsAsync(_currentUser.UserId!.Value, cancellationToken);
        return Ok(payments);
    }

    [HttpGet("{bookingId:guid}")]
    [ProducesResponseType(typeof(BookingDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<BookingDetailDto>> GetDetail(
        Guid bookingId,
        CancellationToken cancellationToken)
    {
        var detail = await _bookingService.GetBookingDetailAsync(_currentUser.UserId!.Value, bookingId, cancellationToken);
        return Ok(detail);
    }

    [HttpPost("{bookingId:guid}/payment")]
    [EnableRateLimiting("payment-upload")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(ManualPaymentSummaryDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<ManualPaymentSummaryDto>> UploadPaymentProof(
        Guid bookingId,
        [FromForm] SubmitManualPaymentForm form,
        CancellationToken cancellationToken)
    {
        if (form.Screenshot is null || form.Screenshot.Length == 0)
        {
            throw DomainException.BadRequest("empty-file", "Payment screenshot image is required.");
        }

        await using var stream = form.Screenshot.OpenReadStream();
        var summary = await _paymentService.SubmitPaymentProofAsync(
            _currentUser.UserId!.Value,
            bookingId,
            new SubmitManualPaymentRequest(form.Method, form.ReferenceNumber, form.SubmittedAmount),
            stream,
            form.Screenshot.FileName,
            cancellationToken);

        return StatusCode(StatusCodes.Status201Created, summary);
    }

    [HttpPost("{bookingId:guid}/cancel")]
    [ProducesResponseType(typeof(BookingDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<BookingDetailDto>> Cancel(
        Guid bookingId,
        [FromBody] CancelBookingRequest request,
        CancellationToken cancellationToken)
    {
        var detail = await _bookingService.CancelByPatientAsync(
            _currentUser.UserId!.Value,
            bookingId,
            request,
            cancellationToken);
        return Ok(detail);
    }

    [HttpPost("{bookingId:guid}/review")]
    [ProducesResponseType(typeof(DoctorReviewDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<DoctorReviewDto>> SubmitReview(
        Guid bookingId,
        [FromBody] SubmitReviewRequest request,
        CancellationToken cancellationToken)
    {
        var review = await _reviewService.SubmitReviewAsync(
            _currentUser.UserId!.Value,
            bookingId,
            request,
            cancellationToken);
        return StatusCode(StatusCodes.Status201Created, review);
    }

    [HttpGet("{bookingId:guid}/diet-plan")]
    [ProducesResponseType(typeof(BookingDietPlanDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<BookingDietPlanDto?>> GetDietPlan(Guid bookingId, CancellationToken cancellationToken)
    {
        var plan = await _workspaceService.GetDietPlanAsync(
            _currentUser.UserId!.Value, UserRoles.Patient, bookingId, cancellationToken);
        return Ok(plan);
    }

    [HttpGet("{bookingId:guid}/messages")]
    [ProducesResponseType(typeof(BookingMessagesResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<BookingMessagesResponseDto>> GetMessages(Guid bookingId, CancellationToken cancellationToken)
    {
        var messages = await _workspaceService.GetMessagesAsync(
            _currentUser.UserId!.Value, UserRoles.Patient, bookingId, cancellationToken);
        return Ok(messages);
    }

    [HttpPost("{bookingId:guid}/messages")]
    [ProducesResponseType(typeof(BookingMessageDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<BookingMessageDto>> SendMessage(
        Guid bookingId,
        [FromBody] SendBookingMessageRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _workspaceService.SendMessageAsync(
            _currentUser.UserId!.Value, UserRoles.Patient, bookingId, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }
}

public sealed class SubmitManualPaymentForm
{
    public string Method { get; set; } = string.Empty;
    public string ReferenceNumber { get; set; } = string.Empty;
    public decimal SubmittedAmount { get; set; }
    public IFormFile? Screenshot { get; set; }
}
