// Models/UserAddress.cs
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TARS_BACKEND.Models
{
    [Table("UserAddresses")]
    public class UserAddress
    {
        [Key]
        public long Id { get; set; }

        public long UserId { get; set; }

        [Required, MaxLength(100)]
        public string ContactName { get; set; } = string.Empty;

        [Required, MaxLength(15)]
        public string ContactPhone { get; set; } = string.Empty;

        [Required, MaxLength(255)]
        public string Address { get; set; } = string.Empty;

        [Required, MaxLength(100)]
        public string Province { get; set; } = string.Empty;

        [Required, MaxLength(10)]
        public string Pincode { get; set; } = string.Empty;

        public bool IsDefault { get; set; } = false;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        [ForeignKey("UserId")]
        public virtual User? User { get; set; }
    }
}