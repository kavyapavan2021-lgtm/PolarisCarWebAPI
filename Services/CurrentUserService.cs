using System.Security.Claims;
using Car.Api.Domain;

namespace Car.Api.Services;

public sealed class CurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public Guid UserId => Guid.Parse(GetRequiredClaim(ClaimTypes.NameIdentifier));

    public string UserName => GetRequiredClaim(ClaimTypes.Name);

    public string UserEmail => GetRequiredClaim(ClaimTypes.Email);

    public bool IsInRole(string role)
    {
        return _httpContextAccessor.HttpContext?.User.IsInRole(role) == true;
    }

    public void EnsureCarAccess()
    {
        if (!CarRoles.All.Any(IsInRole))
        {
            throw new HttpProblemException(StatusCodes.Status403Forbidden, "Access denied", "You do not have a CAR role.");
        }
    }

    private string GetRequiredClaim(string claimType)
    {
        var claim = _httpContextAccessor.HttpContext?.User.FindFirstValue(claimType);
        if (string.IsNullOrWhiteSpace(claim))
        {
            throw new HttpProblemException(StatusCodes.Status401Unauthorized, "Authentication required", "The current request is not authenticated.");
        }

        return claim;
    }
}
