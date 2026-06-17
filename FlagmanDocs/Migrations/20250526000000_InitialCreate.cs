using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace FlagmanDocs.Migrations;

public partial class InitialCreate : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Users",
            columns: table => new
            {
                Id = table.Column<int>(nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                FullName = table.Column<string>(nullable: false),
                Email = table.Column<string>(nullable: false),
                Phone = table.Column<string>(nullable: false),
                PasswordHash = table.Column<string>(nullable: false),
                CreatedAt = table.Column<DateTime>(nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_Users", x => x.Id));

        migrationBuilder.CreateIndex("IX_Users_Email", "Users", "Email", unique: true);
        migrationBuilder.CreateIndex("IX_Users_Phone", "Users", "Phone", unique: true);

        migrationBuilder.CreateTable(
            name: "Organizations",
            columns: table => new
            {
                Id = table.Column<int>(nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Name = table.Column<string>(nullable: false),
                Description = table.Column<string>(nullable: true),
                OwnerId = table.Column<int>(nullable: false),
                CreatedAt = table.Column<DateTime>(nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Organizations", x => x.Id);
                table.ForeignKey("FK_Organizations_Users_OwnerId", x => x.OwnerId, "Users", "Id");
            });

        migrationBuilder.CreateTable(
            name: "OrganizationMembers",
            columns: table => new
            {
                UserId = table.Column<int>(nullable: false),
                OrganizationId = table.Column<int>(nullable: false),
                Role = table.Column<int>(nullable: false),
                JoinedAt = table.Column<DateTime>(nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OrganizationMembers", x => new { x.UserId, x.OrganizationId });
                table.ForeignKey("FK_OrgMembers_Users", x => x.UserId, "Users", "Id", onDelete: ReferentialAction.Cascade);
                table.ForeignKey("FK_OrgMembers_Orgs", x => x.OrganizationId, "Organizations", "Id", onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Invitations",
            columns: table => new
            {
                Id = table.Column<int>(nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Email = table.Column<string>(nullable: false),
                OrganizationId = table.Column<int>(nullable: false),
                Token = table.Column<string>(nullable: false),
                IsAccepted = table.Column<bool>(nullable: false),
                ExpiresAt = table.Column<DateTime>(nullable: false),
                CreatedAt = table.Column<DateTime>(nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Invitations", x => x.Id);
                table.ForeignKey("FK_Invitations_Orgs", x => x.OrganizationId, "Organizations", "Id", onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Departments",
            columns: table => new
            {
                Id = table.Column<int>(nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Name = table.Column<string>(nullable: false),
                OrganizationId = table.Column<int>(nullable: false),
                CreatedAt = table.Column<DateTime>(nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Departments", x => x.Id);
                table.ForeignKey("FK_Departments_Orgs", x => x.OrganizationId, "Organizations", "Id", onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "DepartmentMembers",
            columns: table => new
            {
                UserId = table.Column<int>(nullable: false),
                DepartmentId = table.Column<int>(nullable: false),
                Role = table.Column<int>(nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DepartmentMembers", x => new { x.UserId, x.DepartmentId });
                table.ForeignKey("FK_DeptMembers_Users", x => x.UserId, "Users", "Id", onDelete: ReferentialAction.Cascade);
                table.ForeignKey("FK_DeptMembers_Depts", x => x.DepartmentId, "Departments", "Id", onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Documents",
            columns: table => new
            {
                Id = table.Column<int>(nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Title = table.Column<string>(nullable: false),
                Content = table.Column<string>(nullable: false),
                SenderId = table.Column<int>(nullable: false),
                RecipientId = table.Column<int>(nullable: true),
                DepartmentId = table.Column<int>(nullable: true),
                Status = table.Column<int>(nullable: false),
                CreatedAt = table.Column<DateTime>(nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Documents", x => x.Id);
                table.ForeignKey("FK_Documents_Sender", x => x.SenderId, "Users", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_Documents_Recipient", x => x.RecipientId, "Users", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_Documents_Department", x => x.DepartmentId, "Departments", "Id");
            });

        migrationBuilder.CreateTable(
            name: "DocumentSignatures",
            columns: table => new
            {
                Id = table.Column<int>(nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                DocumentId = table.Column<int>(nullable: false),
                UserId = table.Column<int>(nullable: false),
                SignatureHash = table.Column<string>(nullable: false),
                ConfirmationCode = table.Column<string>(nullable: true),
                IsConfirmed = table.Column<bool>(nullable: false),
                SignedAt = table.Column<DateTime>(nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DocumentSignatures", x => x.Id);
                table.ForeignKey("FK_Signatures_Documents", x => x.DocumentId, "Documents", "Id", onDelete: ReferentialAction.Cascade);
                table.ForeignKey("FK_Signatures_Users", x => x.UserId, "Users", "Id", onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex("IX_DocSignatures_DocumentId_UserId", "DocumentSignatures",
            new[] { "DocumentId", "UserId" }, unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("DocumentSignatures");
        migrationBuilder.DropTable("Documents");
        migrationBuilder.DropTable("DepartmentMembers");
        migrationBuilder.DropTable("Departments");
        migrationBuilder.DropTable("Invitations");
        migrationBuilder.DropTable("OrganizationMembers");
        migrationBuilder.DropTable("Organizations");
        migrationBuilder.DropTable("Users");
    }
}
