using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nutrition.Application.Admin;
using Nutrition.Application.Bookings;
using Nutrition.Application.Common.Interfaces;
using Nutrition.Application.Restaurants;
using Nutrition.Domain.Enums;

namespace Nutrition.Api.Controllers;

[ApiController]
[Authorize(Roles = UserRoles.Admin)]
[Route("api/v1/admin")]
public sealed class AdminController : ControllerBase
{
    private readonly IAdminService _adminService;
    private readonly IRestaurantService _restaurantService;
    private readonly ICurrentUserService _currentUser;

    public AdminController(
        IAdminService adminService,
        IRestaurantService restaurantService,
        ICurrentUserService currentUser)
    {
        _adminService = adminService;
        _restaurantService = restaurantService;
        _currentUser = currentUser;
    }

    [HttpGet("dashboard")]
    public Task<AdminDashboardDto> GetDashboard(CancellationToken ct) =>
        _adminService.GetDashboardAsync(ct);

    [HttpGet("doctors")]
    public Task<IReadOnlyList<AdminDoctorQueueItemDto>> GetDoctors([FromQuery] ApprovalStatus? status, CancellationToken ct) =>
        _adminService.GetDoctorsQueueAsync(status, ct);

    [HttpPost("doctors/{doctorId:guid}/approve")]
    public async Task<IActionResult> ApproveDoctor(Guid doctorId, CancellationToken ct)
    {
        await _adminService.ApproveDoctorAsync(_currentUser.UserId!.Value, doctorId, _currentUser.ClientIp, ct);
        return NoContent();
    }

    [HttpPost("doctors/{doctorId:guid}/reject")]
    public async Task<IActionResult> RejectDoctor(Guid doctorId, [FromBody] RejectWithReasonRequest request, CancellationToken ct)
    {
        await _adminService.RejectDoctorAsync(_currentUser.UserId!.Value, doctorId, request.Reason, _currentUser.ClientIp, ct);
        return NoContent();
    }

    [HttpGet("owners")]
    public Task<IReadOnlyList<AdminOwnerQueueItemDto>> GetOwners([FromQuery] ApprovalStatus? status, CancellationToken ct) =>
        _adminService.GetOwnersQueueAsync(status, ct);

    [HttpPost("owners/{ownerId:guid}/approve")]
    public async Task<IActionResult> ApproveOwner(Guid ownerId, CancellationToken ct)
    {
        await _adminService.ApproveOwnerAsync(_currentUser.UserId!.Value, ownerId, _currentUser.ClientIp, ct);
        return NoContent();
    }

    [HttpPost("owners/{ownerId:guid}/reject")]
    public async Task<IActionResult> RejectOwner(Guid ownerId, [FromBody] RejectWithReasonRequest request, CancellationToken ct)
    {
        await _adminService.RejectOwnerAsync(_currentUser.UserId!.Value, ownerId, request.Reason, _currentUser.ClientIp, ct);
        return NoContent();
    }

    [HttpPost("owners")]
    public async Task<ActionResult<Guid>> CreatePreApprovedOwner([FromBody] CreatePreApprovedOwnerRequest request, CancellationToken ct)
    {
        var id = await _adminService.CreatePreApprovedOwnerAsync(_currentUser.UserId!.Value, request, _currentUser.ClientIp, ct);
        return StatusCode(StatusCodes.Status201Created, id);
    }

    [HttpGet("payments")]
    public Task<IReadOnlyList<AdminPaymentQueueItemDto>> GetPayments([FromQuery] PaymentReviewStatus? status, CancellationToken ct) =>
        _adminService.GetPaymentsQueueAsync(status, ct);

    [HttpPost("payments/{paymentId:guid}/approve")]
    public async Task<IActionResult> ApprovePayment(Guid paymentId, CancellationToken ct)
    {
        await _adminService.ApprovePaymentAsync(_currentUser.UserId!.Value, paymentId, _currentUser.ClientIp, ct);
        return NoContent();
    }

    [HttpPost("payments/{paymentId:guid}/reject")]
    public async Task<IActionResult> RejectPayment(Guid paymentId, [FromBody] RejectWithReasonRequest request, CancellationToken ct)
    {
        await _adminService.RejectPaymentAsync(_currentUser.UserId!.Value, paymentId, request.Reason, _currentUser.ClientIp, ct);
        return NoContent();
    }

    [HttpGet("bookings")]
    public Task<IReadOnlyList<BookingListItemDto>> GetBookings([FromQuery] BookingStatus? status, CancellationToken ct) =>
        _adminService.GetBookingsAsync(status, ct);

    [HttpPost("bookings/{bookingId:guid}/cancel-refund")]
    public async Task<IActionResult> CancelAndRefund(Guid bookingId, [FromBody] RejectWithReasonRequest request, CancellationToken ct)
    {
        await _adminService.CancelAndRefundBookingAsync(_currentUser.UserId!.Value, bookingId, request.Reason, _currentUser.ClientIp, ct);
        return NoContent();
    }

    [HttpGet("ledger")]
    public Task<IReadOnlyList<AdminLedgerRowDto>> GetLedger([FromQuery] LedgerEntryType? type, CancellationToken ct) =>
        _adminService.GetLedgerAsync(type, ct);

    [HttpPost("ledger/payouts/{bookingId:guid}/mark-paid")]
    public async Task<IActionResult> MarkPayoutPaid(Guid bookingId, [FromBody] MarkTransferPaidRequest request, CancellationToken ct)
    {
        await _adminService.MarkDoctorPayoutPaidAsync(_currentUser.UserId!.Value, bookingId, request, _currentUser.ClientIp, ct);
        return NoContent();
    }

    [HttpPost("ledger/refunds/{bookingId:guid}/mark-paid")]
    public async Task<IActionResult> MarkRefundPaid(Guid bookingId, [FromBody] MarkTransferPaidRequest request, CancellationToken ct)
    {
        await _adminService.MarkRefundPaidAsync(_currentUser.UserId!.Value, bookingId, request, _currentUser.ClientIp, ct);
        return NoContent();
    }

    [HttpGet("users")]
    public Task<IReadOnlyList<IdentityUserRecord>> GetUsers([FromQuery] string? search, CancellationToken ct) =>
        _adminService.GetUsersAsync(search, ct);

    [HttpPost("users/{userId:guid}/suspend")]
    public async Task<IActionResult> SuspendUser(Guid userId, CancellationToken ct)
    {
        await _adminService.SuspendUserAsync(_currentUser.UserId!.Value, userId, _currentUser.ClientIp, ct);
        return NoContent();
    }

    [HttpPost("users/{userId:guid}/reactivate")]
    public async Task<IActionResult> ReactivateUser(Guid userId, CancellationToken ct)
    {
        await _adminService.ReactivateUserAsync(_currentUser.UserId!.Value, userId, _currentUser.ClientIp, ct);
        return NoContent();
    }

    [HttpGet("settings/commission")]
    public Task<decimal> GetCommissionRate(CancellationToken ct) =>
        _adminService.GetDefaultCommissionRateAsync(ct);

    [HttpPut("settings/commission")]
    public async Task<IActionResult> UpdateCommissionRate([FromBody] UpdateCommissionRateRequest request, CancellationToken ct)
    {
        await _adminService.UpdateDefaultCommissionRateAsync(_currentUser.UserId!.Value, request.DefaultCommissionRate, _currentUser.ClientIp, ct);
        return NoContent();
    }

    [HttpGet("audit-logs")]
    public Task<IReadOnlyList<AdminAuditLogDto>> GetAuditLogs([FromQuery] int take = 100, CancellationToken ct = default) =>
        _adminService.GetAuditLogsAsync(take, ct);

    [HttpGet("restaurants")]
    public Task<IReadOnlyList<RestaurantListItemDto>> GetRestaurants(CancellationToken ct) =>
        _restaurantService.GetAllRestaurantsForAdminAsync(ct);

    [HttpPost("restaurants")]
    public async Task<ActionResult<RestaurantListItemDto>> CreateRestaurant([FromBody] UpsertRestaurantRequest request, CancellationToken ct)
    {
        var created = await _restaurantService.CreateAdminRestaurantAsync(_currentUser.UserId!.Value, request, _currentUser.ClientIp, ct);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPost("restaurants/{id:guid}/approve")]
    public async Task<IActionResult> ApproveRestaurant(Guid id, CancellationToken ct)
    {
        await _restaurantService.ApproveRestaurantAsync(_currentUser.UserId!.Value, id, _currentUser.ClientIp, ct);
        return NoContent();
    }

    [HttpPost("restaurants/{id:guid}/reject")]
    public async Task<IActionResult> RejectRestaurant(Guid id, [FromBody] RejectWithReasonRequest request, CancellationToken ct)
    {
        await _restaurantService.RejectRestaurantAsync(_currentUser.UserId!.Value, id, request.Reason, _currentUser.ClientIp, ct);
        return NoContent();
    }

    [HttpGet("offers")]
    public Task<IReadOnlyList<RestaurantOfferDto>> GetOffers(CancellationToken ct) =>
        _restaurantService.GetAllOffersForAdminAsync(ct);

    [HttpPost("offers")]
    public async Task<ActionResult<RestaurantOfferDto>> CreateOffer([FromBody] UpsertOfferRequest request, CancellationToken ct)
    {
        var created = await _restaurantService.CreateAdminOfferAsync(_currentUser.UserId!.Value, request, _currentUser.ClientIp, ct);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPost("offers/{id:guid}/approve")]
    public async Task<IActionResult> ApproveOffer(Guid id, CancellationToken ct)
    {
        await _restaurantService.ApproveOfferAsync(_currentUser.UserId!.Value, id, _currentUser.ClientIp, ct);
        return NoContent();
    }

    [HttpPost("offers/{id:guid}/reject")]
    public async Task<IActionResult> RejectOffer(Guid id, [FromBody] RejectWithReasonRequest request, CancellationToken ct)
    {
        await _restaurantService.RejectOfferAsync(_currentUser.UserId!.Value, id, request.Reason, _currentUser.ClientIp, ct);
        return NoContent();
    }
}
