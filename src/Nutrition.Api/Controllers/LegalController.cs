using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nutrition.Application.Auth;
using Nutrition.Application.Common.Interfaces;
using Nutrition.Application.Legal;

namespace Nutrition.Api.Controllers;

[ApiController]
[Route("api/v1/legal")]
public sealed class LegalController : ControllerBase
{
    private readonly IPrivacyPolicyService _privacyPolicyService;
    private readonly ICurrentUserService _currentUser;

    public LegalController(
        IPrivacyPolicyService privacyPolicyService,
        ICurrentUserService currentUser)
    {
        _privacyPolicyService = privacyPolicyService;
        _currentUser = currentUser;
    }

    [HttpGet("privacy-policy")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(PrivacyPolicyDto), StatusCodes.Status200OK)]
    public ActionResult<PrivacyPolicyDto> GetPrivacyPolicy([FromQuery] string? lang = null)
    {
        var locale = string.IsNullOrWhiteSpace(lang) ? _currentUser.PreferredCulture : lang;
        return Ok(_privacyPolicyService.GetPrivacyPolicy(locale));
    }
}
