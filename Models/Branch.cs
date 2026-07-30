using System.ComponentModel.DataAnnotations;

namespace TARS_BACKEND.Models;

public class Branch
{
    [MaxLength(20)]
    public string Id { get; set; } = null!;

    [MaxLength(100)]
    public string BranchName { get; set; } = null!;

    [MaxLength(15)]
    public string PhoneNumber { get; set; } = null!;

    [MaxLength(255)]
    public string Address { get; set; } = null!;

    [MaxLength(80)]
    public string Province { get; set; } = null!;

    [MaxLength(10)]
    public string Pincode { get; set; } = null!;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<User> Users { get; set; } = new List<User>();
}
