using Microsoft.EntityFrameworkCore;
using Car.Api.Contracts;
using Car.Api.Data;

namespace Car.Api.Services;

public sealed class AuthService
{
    private readonly CarDbContext _dbContext;
    private readonly PasswordService _passwordService;
    private readonly JwtTokenService _jwtTokenService;

    public AuthService(CarDbContext dbContext, PasswordService passwordService, JwtTokenService jwtTokenService)
    {
        _dbContext = dbContext;
        _passwordService = passwordService;
        _jwtTokenService = jwtTokenService;
    }

    public async Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
        {
            throw new HttpProblemException(StatusCodes.Status400BadRequest, "Invalid login", "Username and password are required.");
        }

        var normalizedUsername = request.Username.Trim().ToLowerInvariant();
        var user = await _dbContext.Users
            .Include(item => item.Roles)
            .SingleOrDefaultAsync(item => item.Username.ToLower() == normalizedUsername, cancellationToken);

        if (user is null || !_passwordService.VerifyPassword(user, request.Password))
        {
            throw new HttpProblemException(StatusCodes.Status401Unauthorized, "Login failed", "Invalid username or password.");
        }

        return _jwtTokenService.CreateToken(user);
    }

    public async Task<IReadOnlyList<UserSummaryResponse>> GetUsersAsync(CancellationToken cancellationToken)
    {
        var users = await _dbContext.Users
            .AsNoTracking()
            .Include(item => item.Roles)
            .OrderBy(item => item.DisplayName)
            .ToListAsync(cancellationToken);

        return users
            .Select(user => new UserSummaryResponse(
                user.Id,
                user.Username,
                user.DisplayName,
                user.Email,
                user.Roles.Select(role => role.RoleName).OrderBy(role => role).ToArray()))
            .ToList();
    }
}
