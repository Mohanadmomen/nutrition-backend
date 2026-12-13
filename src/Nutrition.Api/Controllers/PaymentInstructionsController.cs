using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Nutrition.Application.Bookings;
using Nutrition.Application.Common.Options;
using Nutrition.Domain.Enums;

namespace Nutrition.Api.Controllers;

[ApiController]
[Authorize(Roles = UserRoles.Patient)]
[Route("api/v1/payment-instructions")]
public sealed class PaymentInstructionsController : ControllerBase
{
    private readonly ManualPaymentOptions _options;

    public PaymentInstructionsController(IOptions<ManualPaymentOptions> options)
    {
        _options = options.Value;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PaymentInstructionsDto), StatusCodes.Status200OK)]
    public ActionResult<PaymentInstructionsDto> Get()
    {
        return Ok(new PaymentInstructionsDto(
            _options.InstaPayHandle,
            _options.VodafoneCashNumber,
            _options.AccountHolderName,
            _options.HoldDurationMinutes,
            "قم بتحويل مبلغ الجلسة عبر إنستا باي أو فودافون كاش خلال 30 دقيقة، ثم ارفع صورة الإيصال ورقم المرجع. سيقوم فريقنا بالتحقق من وصول المبلغ وتأكيد الحجز.",
            "Transfer the session amount via InstaPay or Vodafone Cash within 30 minutes, then upload your transfer screenshot and transaction reference. Our team verifies that funds arrived before confirming your booking."));
    }
}
