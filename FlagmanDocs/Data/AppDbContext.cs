using FlagmanDocs.Models;
using Microsoft.EntityFrameworkCore;

namespace FlagmanDocs.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<OrganizationMember> OrganizationMembers => Set<OrganizationMember>();
    public DbSet<DepartmentMember> DepartmentMembers => Set<DepartmentMember>();
    public DbSet<Invitation> Invitations => Set<Invitation>();
    public DbSet<Document> Documents => Set<Document>();
    public DbSet<DocumentSignature> DocumentSignatures => Set<DocumentSignature>();

    protected override void OnModelCreating(ModelBuilder mb)
    {
        // User — уникальный email и телефон
        mb.Entity<User>()
            .HasIndex(u => u.Email).IsUnique();
        mb.Entity<User>()
            .HasIndex(u => u.Phone).IsUnique();

        // OrganizationMember — составной ключ
        mb.Entity<OrganizationMember>()
            .HasKey(om => new { om.UserId, om.OrganizationId });

        // DepartmentMember — составной ключ
        mb.Entity<DepartmentMember>()
            .HasKey(dm => new { dm.UserId, dm.DepartmentId });

        // Document → отправитель
        mb.Entity<Document>()
            .HasOne(d => d.Sender)
            .WithMany()
            .HasForeignKey(d => d.SenderId)
            .OnDelete(DeleteBehavior.Restrict);

        // Document → получатель (может быть null при рассылке по отделу)
        mb.Entity<Document>()
            .HasOne(d => d.Recipient)
            .WithMany()
            .HasForeignKey(d => d.RecipientId)
            .OnDelete(DeleteBehavior.Restrict);

        // DocumentSignature → уникальная подпись на документ от пользователя
        mb.Entity<DocumentSignature>()
            .HasIndex(ds => new { ds.DocumentId, ds.UserId }).IsUnique();
    }
}
