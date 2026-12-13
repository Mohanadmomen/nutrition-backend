using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nutrition.Application.Common.Interfaces;
using Nutrition.Application.Files;

namespace Nutrition.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/files")]
public sealed class FilesController : ControllerBase
{
    private readonly IFileService _fileService;
    private readonly ICurrentUserService _currentUser;

    public FilesController(IFileService fileService, ICurrentUserService currentUser)
    {
        _fileService = fileService;
        _currentUser = currentUser;
    }

    [HttpGet("{fileId:guid}")]
    public async Task<IActionResult> Download(Guid fileId, CancellationToken cancellationToken)
    {
        var result = await _fileService.OpenAuthorizedFileAsync(
            fileId,
            _currentUser.UserId!.Value,
            _currentUser.Role ?? string.Empty,
            cancellationToken);

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Cache-Control"] = "private, no-store";

        return File(result.Stream, result.ContentType, result.OriginalFileName);
    }
}
