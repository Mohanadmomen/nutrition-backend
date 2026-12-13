using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Nutrition.Application.Auth;
using Nutrition.Application.Common.Interfaces;
using Nutrition.Application.Doctors;
using Nutrition.Application.Restaurants;
using Nutrition.Domain.Exceptions;

namespace Nutrition.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly IRestaurantService _restaurantService;
    private readonly ICurrentUserService _currentUser;

    public AuthController(
        IAuthService authService,
        IRestaurantService restaurantService,
        ICurrentUserService currentUser)
    {
        _authService = authService;
        _restaurantService = restaurantService;
        _currentUser = currentUser;
    }

    [HttpPost("register/patient")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<AuthResponse>> RegisterPatient(
        [FromBody] RegisterPatientRequest request,
        CancellationToken cancellationToken)
    {
        var response = await _authService.RegisterPatientAsync(request, _currentUser.ClientIp, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, response);
    }

    [HttpPost("register/doctor")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<AuthResponse>> RegisterDoctor(
        [FromForm] RegisterDoctorForm form,
        CancellationToken cancellationToken)
    {
        if (form.LicenseFile is null || form.LicenseFile.Length == 0)
        {
            throw DomainException.BadRequest("empty-file", "Doctor license document is required.");
        }

        var request = new RegisterDoctorRequest(
            form.FullName,
            form.Email,
            form.Password,
            form.Specialty,
            form.SessionPriceEgp,
            form.SessionDurationMinutes,
            form.LicenseNumber,
            form.PreferredLocale,
            form.CityArea,
            form.Bio);

        await using var stream = form.LicenseFile.OpenReadStream();
        var response = await _authService.RegisterDoctorAsync(
            request,
            stream,
            form.LicenseFile.FileName,
            _currentUser.ClientIp,
            cancellationToken);

        return StatusCode(StatusCodes.Status201Created, response);
    }

    [HttpPost("register/restaurant-owner")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    public async Task<ActionResult<Guid>> RegisterRestaurantOwner(
        [FromBody] RegisterOwnerRequest request,
        CancellationToken cancellationToken)
    {
        var id = await _restaurantService.RegisterOwnerAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, id);
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<AuthResponse>> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken)
    {
        var response = await _authService.LoginAsync(request, _currentUser.ClientIp, cancellationToken);
        return Ok(response);
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<AuthResponse>> Refresh(
        [FromBody] RefreshTokenRequest request,
        CancellationToken cancellationToken)
    {
        var response = await _authService.RefreshAsync(request, _currentUser.ClientIp, cancellationToken);
        return Ok(response);
    }

    [HttpPost("logout")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(
        [FromBody] LogoutRequest request,
        CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId!.Value;
        await _authService.LogoutAsync(userId, request, cancellationToken);
        return NoContent();
    }
}

public sealed class RegisterDoctorForm
{
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string Specialty { get; set; } = string.Empty;
    public decimal SessionPriceEgp { get; set; }
    public int SessionDurationMinutes { get; set; } = 45;
    public string LicenseNumber { get; set; } = string.Empty;
    public string? PreferredLocale { get; set; }
    public string? CityArea { get; set; }
    public string? Bio { get; set; }
    public IFormFile? LicenseFile { get; set; }
}
