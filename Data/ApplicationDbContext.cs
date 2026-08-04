using Microsoft.EntityFrameworkCore;
using TARS_BACKEND.Models;

namespace TARS_BACKEND.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<PricingRule> PricingRules => Set<PricingRule>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderLog> OrderLogs => Set<OrderLog>();
    public DbSet<Complaint> Complaints => Set<Complaint>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<ShipperSettlement> ShipperSettlements => Set<ShipperSettlement>();
    public DbSet<InternalMessage> InternalMessages => Set<InternalMessage>();
    public DbSet<UserAddress> UserAddresses { get; set; }
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Branch>(entity =>
        {
            entity.ToTable("Branches");
            entity.HasKey(b => b.Id);
            entity.Property(b => b.Id).HasColumnName("id").HasColumnType("varchar(20)");
            entity.Property(b => b.BranchName).HasColumnName("branch_name").HasMaxLength(100);
            entity.Property(b => b.PhoneNumber).HasColumnName("phone_number").HasColumnType("varchar(15)");
            entity.Property(b => b.Address).HasColumnName("address").HasMaxLength(255);
            entity.Property(b => b.Province).HasColumnName("province").HasMaxLength(100);
            entity.Property(b => b.Pincode).HasColumnName("pincode").HasColumnType("varchar(10)");
            entity.Property(b => b.CreatedAt).HasColumnName("created_at").HasColumnType("datetime").HasDefaultValueSql("CURRENT_TIMESTAMP");
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("Users");
            entity.HasKey(u => u.Id);
            entity.Property(u => u.Id).HasColumnName("id");
            entity.Property(u => u.FullName).HasColumnName("full_name").HasMaxLength(100);
            entity.Property(u => u.PhoneNumber).HasColumnName("phone_number").HasColumnType("varchar(15)");
            entity.Property(u => u.Email).HasColumnName("email").HasColumnType("varchar(100)");
            entity.Property(u => u.PasswordHash).HasColumnName("password_hash").HasColumnType("varchar(255)");
            entity.Property(u => u.Role).HasColumnName("role").HasColumnType("varchar(20)");
            entity.Property(u => u.BranchId).HasColumnName("branch_id").HasColumnType("varchar(20)");
            entity.Property(u => u.Status).HasColumnName("status").HasColumnType("varchar(20)").HasDefaultValue("ACTIVE");
            entity.Property(u => u.CreatedAt).HasColumnName("created_at").HasColumnType("datetime").HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.HasIndex(u => u.PhoneNumber).IsUnique();
            entity.HasIndex(u => u.Email).IsUnique().HasFilter("[email] IS NOT NULL");
            entity.HasOne(u => u.Branch)
                .WithMany(b => b.Users)
                .HasForeignKey(u => u.BranchId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<PricingRule>(entity =>
        {
            entity.ToTable("PricingRules");
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Id).HasColumnName("id");
            entity.Property(p => p.FromProvince).HasColumnName("from_province").HasMaxLength(100);
            entity.Property(p => p.ToProvince).HasColumnName("to_province").HasMaxLength(100);
            entity.Property(p => p.BasePrice).HasColumnName("base_price").HasPrecision(18, 2);
            entity.Property(p => p.BaseWeight).HasColumnName("base_weight").HasPrecision(10, 2);
            entity.Property(p => p.PricePerKg).HasColumnName("price_per_kg").HasPrecision(18, 2);
            entity.Property(p => p.UpdatedAt).HasColumnName("updated_at").HasColumnType("datetime").HasDefaultValueSql("CURRENT_TIMESTAMP");
        });

        modelBuilder.Entity<Order>(entity =>
        {
            entity.ToTable("Orders");
            entity.HasKey(o => o.Id);
            entity.Property(o => o.Id).HasColumnName("id");
            entity.Property(o => o.OrderCode).HasColumnName("order_code").HasColumnType("varchar(50)");
            entity.Property(o => o.UserId).HasColumnName("user_id");
            entity.Property(o => o.SenderName).HasColumnName("sender_name").HasMaxLength(100);
            entity.Property(o => o.SenderPhone).HasColumnName("sender_phone").HasColumnType("varchar(15)");
            entity.Property(o => o.SenderAddress).HasColumnName("sender_address").HasMaxLength(255);
            entity.Property(o => o.SenderProvince).HasColumnName("sender_province").HasMaxLength(100);
            entity.Property(o => o.SenderPincode).HasColumnName("sender_pincode").HasColumnType("varchar(10)");
            entity.Property(o => o.ReceiverName).HasColumnName("receiver_name").HasMaxLength(100);
            entity.Property(o => o.ReceiverPhone).HasColumnName("receiver_phone").HasColumnType("varchar(15)");
            entity.Property(o => o.ReceiverAddress).HasColumnName("receiver_address").HasMaxLength(255);
            entity.Property(o => o.ReceiverProvince).HasColumnName("receiver_province").HasMaxLength(100);
            entity.Property(o => o.ReceiverPincode).HasColumnName("receiver_pincode").HasColumnType("varchar(10)");
            entity.Property(o => o.Weight).HasColumnName("weight").HasPrecision(10, 2);
            entity.Property(o => o.Length).HasColumnName("length").HasPrecision(10, 2);
            entity.Property(o => o.Width).HasColumnName("width").HasPrecision(10, 2);
            entity.Property(o => o.Height).HasColumnName("height").HasPrecision(10, 2);
            entity.Property(o => o.VolumeWeight).HasColumnName("volume_weight").HasPrecision(10, 2);
            entity.Property(o => o.ShippingFee).HasColumnName("shipping_fee").HasPrecision(18, 2);
            entity.Property(o => o.PaymentPayer).HasColumnName("payment_payer").HasColumnType("varchar(20)");
            entity.Property(o => o.IsCod).HasColumnName("is_cod").HasColumnType("bit").HasDefaultValue(false);
            entity.Property(o => o.CodAmount).HasColumnName("cod_amount").HasPrecision(18, 2).HasDefaultValue(0m);
            entity.Property(o => o.PickupType).HasColumnName("pickup_type").HasColumnType("varchar(20)");
            entity.Property(o => o.ImagesBeforePack).HasColumnName("images_before_pack").HasColumnType("nvarchar(max)");
            entity.Property(o => o.ImagesAfterPack).HasColumnName("images_after_pack").HasColumnType("nvarchar(max)");
            entity.Property(o => o.ProofDeliveryImages).HasColumnName("proof_delivery_images").HasColumnType("nvarchar(max)");
            entity.Property(o => o.CurrentBranchId).HasColumnName("current_branch_id").HasColumnType("varchar(20)");
            entity.Property(o => o.PickupShipperId).HasColumnName("pickup_shipper_id");
            entity.Property(o => o.DeliveryShipperId).HasColumnName("delivery_shipper_id");
            entity.Property(o => o.Status).HasColumnName("status").HasColumnType("varchar(30)");
            entity.Property(o => o.CancelNote).HasColumnName("cancel_note").HasMaxLength(500);
            entity.Property(o => o.SlaStatus).HasColumnName("sla_status").HasColumnType("varchar(20)").HasDefaultValue("ON_TRACK");
            entity.Property(o => o.CreatedAt).HasColumnName("created_at").HasColumnType("datetime").HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.Property(o => o.DeadlineAt).HasColumnName("deadline_at").HasColumnType("datetime");
            entity.Property(o => o.DeliveredAt).HasColumnName("delivered_at").HasColumnType("datetime");
            entity.Property(o => o.Version).HasColumnName("version").HasDefaultValue(1).IsConcurrencyToken();
            entity.HasIndex(o => o.OrderCode).IsUnique().HasDatabaseName("IX_Orders_OrderCode");
            entity.HasIndex(o => new { o.CurrentBranchId, o.Status }).HasDatabaseName("IX_Orders_Branch_Status");
            entity.HasIndex(o => new { o.Status, o.CreatedAt, o.SlaStatus })
                .HasDatabaseName("IX_Orders_SLA_ActiveCheck")
                .HasFilter("[status] NOT IN (N'DELIVERED', N'CANCELLED') AND [sla_status] = N'ON_TRACK'");
            entity.HasOne(o => o.User)
                .WithMany()
                .HasForeignKey(o => o.UserId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(o => o.CurrentBranch)
                .WithMany()
                .HasForeignKey(o => o.CurrentBranchId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(o => o.PickupShipper)
                .WithMany()
                .HasForeignKey(o => o.PickupShipperId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(o => o.DeliveryShipper)
                .WithMany()
                .HasForeignKey(o => o.DeliveryShipperId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<OrderLog>(entity =>
        {
            entity.ToTable("OrderLogs");
            entity.HasKey(l => l.Id);
            entity.Property(l => l.Id).HasColumnName("id");
            entity.Property(l => l.OrderId).HasColumnName("order_id");
            entity.Property(l => l.ActorId).HasColumnName("actor_id");
            entity.Property(l => l.Action).HasColumnName("action").HasColumnType("varchar(50)");
            entity.Property(l => l.FromBranchId).HasColumnName("from_branch_id").HasColumnType("varchar(20)");
            entity.Property(l => l.ToBranchId).HasColumnName("to_branch_id").HasColumnType("varchar(20)");
            entity.Property(l => l.Note).HasColumnName("note").HasMaxLength(255);
            entity.Property(l => l.CreatedAt).HasColumnName("created_at").HasColumnType("datetime").HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.HasIndex(l => l.OrderId).HasDatabaseName("IX_OrderLogs_OrderId");
            entity.HasOne(l => l.Order)
                .WithMany(o => o.Logs)
                .HasForeignKey(l => l.OrderId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(l => l.Actor)
                .WithMany()
                .HasForeignKey(l => l.ActorId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(l => l.FromBranch)
                .WithMany()
                .HasForeignKey(l => l.FromBranchId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(l => l.ToBranch)
                .WithMany()
                .HasForeignKey(l => l.ToBranchId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<Complaint>(entity =>
        {
            entity.ToTable("Complaints");
            entity.HasKey(c => c.Id);
            entity.Property(c => c.Id).HasColumnName("id");
            entity.Property(c => c.OrderId).HasColumnName("order_id");
            entity.Property(c => c.CreatorId).HasColumnName("creator_id");
            entity.Property(c => c.HandlerId).HasColumnName("handler_id");
            entity.Property(c => c.Type).HasColumnName("type").HasColumnType("varchar(30)");
            entity.Property(c => c.Title).HasColumnName("title").HasMaxLength(150);
            entity.Property(c => c.Content).HasColumnName("content").HasColumnType("nvarchar(max)");
            entity.Property(c => c.Resolution).HasColumnName("resolution").HasColumnType("nvarchar(max)");
            entity.Property(c => c.Status).HasColumnName("status").HasColumnType("varchar(20)").HasDefaultValue("PENDING");
            entity.Property(c => c.CreatedAt).HasColumnName("created_at").HasColumnType("datetime").HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.HasOne(c => c.Order)
                .WithMany(o => o.Complaints)
                .HasForeignKey(c => c.OrderId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(c => c.Creator)
                .WithMany()
                .HasForeignKey(c => c.CreatorId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(c => c.Handler)
                .WithMany()
                .HasForeignKey(c => c.HandlerId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<Notification>(entity =>
        {
            entity.ToTable("Notifications");
            entity.HasKey(n => n.Id);
            entity.Property(n => n.Id).HasColumnName("id");
            entity.Property(n => n.UserId).HasColumnName("user_id");
            entity.Property(n => n.OrderId).HasColumnName("order_id");
            entity.Property(n => n.Title).HasColumnName("title").HasMaxLength(150);
            entity.Property(n => n.Message).HasColumnName("message").HasMaxLength(500);
            entity.Property(n => n.IsRead).HasColumnName("is_read").HasColumnType("bit").HasDefaultValue(false);
            entity.Property(n => n.CreatedAt).HasColumnName("created_at").HasColumnType("datetime").HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.HasOne(n => n.User)
                .WithMany()
                .HasForeignKey(n => n.UserId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(n => n.Order)
                .WithMany(o => o.Notifications)
                .HasForeignKey(n => n.OrderId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<ShipperSettlement>(entity =>
        {
            entity.ToTable("ShipperSettlements");
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Id).HasColumnName("id");
            entity.Property(s => s.ShipperId).HasColumnName("shipper_id");
            entity.Property(s => s.SettlementDate).HasColumnName("settlement_date").HasColumnType("date");
            entity.Property(s => s.TotalPicked).HasColumnName("total_picked").HasDefaultValue(0);
            entity.Property(s => s.TotalDelivered).HasColumnName("total_delivered").HasDefaultValue(0);
            entity.Property(s => s.TotalFailed).HasColumnName("total_failed").HasDefaultValue(0);
            entity.Property(s => s.TotalCodCollected).HasColumnName("total_cod_collected").HasPrecision(18, 2).HasDefaultValue(0m);
            entity.Property(s => s.EstimatedSalary).HasColumnName("estimated_salary").HasPrecision(18, 2).HasDefaultValue(0m);
            entity.Property(s => s.UpdatedAt).HasColumnName("updated_at").HasColumnType("datetime").HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.HasOne(s => s.Shipper)
                .WithMany()
                .HasForeignKey(s => s.ShipperId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<InternalMessage>(entity =>
        {
            entity.ToTable("InternalMessages");
            entity.HasKey(m => m.Id);
            entity.Property(m => m.Id).HasColumnName("id");
            entity.Property(m => m.SenderId).HasColumnName("sender_id");
            entity.Property(m => m.ReceiverId).HasColumnName("receiver_id");
            entity.Property(m => m.Content).HasColumnName("content").HasMaxLength(1000);
            entity.Property(m => m.IsRead).HasColumnName("is_read").HasColumnType("bit").HasDefaultValue(false);
            entity.Property(m => m.CreatedAt).HasColumnName("created_at").HasColumnType("datetime").HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.HasIndex(m => new { m.SenderId, m.ReceiverId, m.CreatedAt }).HasDatabaseName("IX_InternalMessages_Conversation");
            entity.HasOne(m => m.Sender)
                .WithMany()
                .HasForeignKey(m => m.SenderId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(m => m.Receiver)
                .WithMany()
                .HasForeignKey(m => m.ReceiverId)
                .OnDelete(DeleteBehavior.NoAction);
        });
        modelBuilder.Entity<UserAddress>()
        .HasOne(a => a.User)
        .WithMany()
        .HasForeignKey(a => a.UserId)
        .OnDelete(DeleteBehavior.Cascade);
    }
}
