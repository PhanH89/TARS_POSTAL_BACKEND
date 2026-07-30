using Microsoft.EntityFrameworkCore;
using TARS_BACKEND.Data;
using TARS_BACKEND.DTOs;
using TARS_BACKEND.Helpers;
using TARS_BACKEND.Models;

namespace TARS_BACKEND.Services;

public interface IAuthService
{
    Task<AuthResponseDto> LoginAsync(LoginRequestDto request);
    Task<UserResponseDto> RegisterAsync(RegisterRequestDto request, bool allowRoleSelection = false);
}

public class AuthService : IAuthService
{
    private readonly ApplicationDbContext _db;
    private readonly IJwtService _jwtService;

    public AuthService(ApplicationDbContext db, IJwtService jwtService)
    {
        _db = db;
        _jwtService = jwtService;
    }

    public async Task<AuthResponseDto> LoginAsync(LoginRequestDto request)
    {
        var login = request.Username.Trim();
        var user = await _db.Users.SingleOrDefaultAsync(u => u.PhoneNumber == login || u.Email == login);
        if (user is null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
        {
            throw new UnauthorizedAccessException("Invalid credentials.");
        }

        if (!user.Status.Equals("ACTIVE", StringComparison.OrdinalIgnoreCase))
        {
            throw new UnauthorizedAccessException("Account is inactive.");
        }

        return new AuthResponseDto(_jwtService.GenerateToken(user), ToDto(user));
    }

    public async Task<UserResponseDto> RegisterAsync(RegisterRequestDto request, bool allowRoleSelection = false)
    {
        if (!PhoneNumberValidator.IsVietnamesePhoneNumber(request.PhoneNumber))
        {
            throw new BadHttpRequestException("PhoneNumber must be a valid Vietnamese phone number.");
        }

        if (await _db.Users.AnyAsync(u => u.PhoneNumber == request.PhoneNumber))
        {
            throw new BadHttpRequestException("PhoneNumber already exists.");
        }

        if (!string.IsNullOrWhiteSpace(request.Email) && await _db.Users.AnyAsync(u => u.Email == request.Email))
        {
            throw new BadHttpRequestException("Email already exists.");
        }

        var role = allowRoleSelection && !string.IsNullOrWhiteSpace(request.Role)
            ? request.Role.ToUpperInvariant()
            : UserRoles.User;

        if (!UserRoles.All.Contains(role))
        {
            throw new BadHttpRequestException("Role must be ADMIN, SHIPPER, or USER.");
        }

        var user = new User
        {
            PhoneNumber = request.PhoneNumber,
            FullName = request.FullName,
            Email = request.Email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            Role = role,
            BranchId = request.BranchId
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        return ToDto(user);
    }

    private static UserResponseDto ToDto(User user)
    {
        return new UserResponseDto(user.Id, user.PhoneNumber, user.Email, user.FullName, user.Role, user.BranchId, user.Status);
    }
}
