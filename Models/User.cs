namespace TARS_BACKEND.Models;

public class User
{
    public long Id { get; set; }

    public string FullName { get; set; } = null!;
    
    public string PhoneNumber { get; set; } = null!;

    public string? Email { get; set; }

    public string PasswordHash { get; set; } = null!;

    public string Role { get; set; } = UserRoles.User;

    public string? BranchId { get; set; }

    public Branch? Branch { get; set; }

    public string Status { get; set; } = "ACTIVE";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public static class UserRoles
{
    public const string Admin = "ADMIN";
    public const string Shipper = "SHIPPER";
    public const string User = "USER";

    public static readonly HashSet<string> All = new(StringComparer.OrdinalIgnoreCase)
    {
        Admin,
        Shipper,
        User
    };
}
