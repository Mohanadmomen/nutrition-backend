using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nutrition.AdminWeb.Components;
using Nutrition.Application;
using Nutrition.Application.Files;
using Nutrition.Domain.Enums;
using Nutrition.Infrastructure;
using Nutrition.Infrastructure.Identity;
using Nutrition.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme)
    .AddCookie(IdentityConstants.ApplicationScheme, options =>
    {
        options.LoginPath = "/login";
        options.AccessDeniedPath = "/access-denied";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
    });

builder.Services.AddAuthorization();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddHttpContextAccessor();

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var arCulture = new CultureInfo("ar")
{
    NumberFormat = (NumberFormatInfo)CultureInfo.InvariantCulture.NumberFormat.Clone()
};
var enCulture = new CultureInfo("en");
var supportedCultures = new[] { arCulture, enCulture };
builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    options.DefaultRequestCulture = new RequestCulture(arCulture, arCulture);
    options.SupportedCultures = supportedCultures;
    options.SupportedUICultures = supportedCultures;
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseRequestLocalization();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

// Cookie sign-in endpoint for Blazor Admin & RestaurantOwner login form
app.MapPost("/auth/login-post", async (
    HttpContext httpContext,
    [FromForm] string email,
    [FromForm] string password,
    UserManager<AppUser> userManager) =>
{
    var user = await userManager.FindByEmailAsync(email.Trim());
    if (user is null || !user.IsActive || user.IsDeleted)
    {
        return Results.Redirect("/login?error=invalid");
    }

    var valid = await userManager.CheckPasswordAsync(user, password);
    if (!valid)
    {
        return Results.Redirect("/login?error=invalid");
    }

    var roles = await userManager.GetRolesAsync(user);
    var role = roles.FirstOrDefault() ?? string.Empty;
    if (role != UserRoles.Admin && role != UserRoles.RestaurantOwner)
    {
        return Results.Redirect("/login?error=role");
    }

    var claims = new List<Claim>
    {
        new(ClaimTypes.NameIdentifier, user.Id.ToString()),
        new(ClaimTypes.Name, user.FullName),
        new(ClaimTypes.Email, user.Email ?? string.Empty),
        new(ClaimTypes.Role, role)
    };

    var identity = new ClaimsIdentity(claims, IdentityConstants.ApplicationScheme);
    await httpContext.SignInAsync(IdentityConstants.ApplicationScheme, new ClaimsPrincipal(identity));

    return Results.Redirect(role == UserRoles.Admin ? "/admin" : "/owner");
});

app.MapPost("/auth/logout-post", async (HttpContext httpContext) =>
{
    await httpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
    return Results.Redirect("/login");
});

app.MapGet("/culture/set", (HttpContext httpContext, string culture, string? redirectUri) =>
{
    var safeCulture = culture == "en" ? "en" : "ar";
    httpContext.Response.Cookies.Append(
        CookieRequestCultureProvider.DefaultCookieName,
        CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(safeCulture)),
        new CookieOptions { Expires = DateTimeOffset.UtcNow.AddYears(1), HttpOnly = false, SameSite = SameSiteMode.Lax });

    var target = !string.IsNullOrWhiteSpace(redirectUri) && Uri.IsWellFormedUriString(redirectUri, UriKind.Relative)
        ? redirectUri
        : "/admin";
    return Results.LocalRedirect(target);
});

// Authorized private file viewer for licenses and payment screenshots
app.MapGet("/files/{fileId:guid}", async (
    Guid fileId,
    HttpContext httpContext,
    IFileService fileService,
    CancellationToken ct) =>
{
    var userIdStr = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
    var role = httpContext.User.FindFirstValue(ClaimTypes.Role) ?? string.Empty;
    if (!Guid.TryParse(userIdStr, out var userId))
    {
        return Results.Unauthorized();
    }

    var result = await fileService.OpenAuthorizedFileAsync(fileId, userId, role, ct);
    httpContext.Response.Headers["X-Content-Type-Options"] = "nosniff";
    httpContext.Response.Headers["Cache-Control"] = "private, no-store";
    return Results.File(result.Stream, result.ContentType, enableRangeProcessing: false);
}).RequireAuthorization();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (db.Database.IsRelational())
    {
        await db.Database.MigrateAsync();
        await IdentitySeeder.SeedAsync(app.Services);
    }
}

app.Run();
