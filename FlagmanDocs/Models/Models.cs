namespace FlagmanDocs.Models;

// ─── Пользователь ───────────────────────────────────────────────────────────
public class User
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;

    /// <summary>Номер телефона — используется как основа для генерации подписи</summary>
    public string Phone { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<OrganizationMember> OrganizationMemberships { get; set; } = new List<OrganizationMember>();
    public ICollection<DepartmentMember> DepartmentMemberships { get; set; } = new List<DepartmentMember>();
}

// ─── Организация ────────────────────────────────────────────────────────────
public class Organization
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int OwnerId { get; set; }
    public User Owner { get; set; } = null!;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Department> Departments { get; set; } = new List<Department>();
    public ICollection<OrganizationMember> Members { get; set; } = new List<OrganizationMember>();
}

// ─── Членство в организации ──────────────────────────────────────────────────
public class OrganizationMember
{
    public int UserId { get; set; }
    public User User { get; set; } = null!;

    public int OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;

    public OrganizationRole Role { get; set; } = OrganizationRole.Employee;
    public DateTime JoinedAt { get; set; } = DateTime.UtcNow;
}

public enum OrganizationRole
{
    Owner,
    Admin,
    Employee
}

// ─── Отдел ───────────────────────────────────────────────────────────────────
public class Department
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<DepartmentMember> Members { get; set; } = new List<DepartmentMember>();
}

// ─── Членство в отделе ───────────────────────────────────────────────────────
public class DepartmentMember
{
    public int UserId { get; set; }
    public User User { get; set; } = null!;

    public int DepartmentId { get; set; }
    public Department Department { get; set; } = null!;

    public DepartmentRole Role { get; set; } = DepartmentRole.Employee;
}

public enum DepartmentRole
{
    Head,       // Начальник отдела
    Employee    // Сотрудник
}

// ─── Приглашение ─────────────────────────────────────────────────────────────
public class Invitation
{
    public int Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public int OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;
    public string Token { get; set; } = Guid.NewGuid().ToString("N");
    public bool IsAccepted { get; set; } = false;
    public DateTime ExpiresAt { get; set; } = DateTime.UtcNow.AddDays(7);
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

// ─── Документ ────────────────────────────────────────────────────────────────
public class Document
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;

    public int SenderId { get; set; }
    public User Sender { get; set; } = null!;

    /// <summary>null — если документ отправлен всему отделу</summary>
    public int? RecipientId { get; set; }
    public User? Recipient { get; set; }

    /// <summary>null — если документ адресован конкретному пользователю</summary>
    public int? DepartmentId { get; set; }
    public Department? Department { get; set; }

    public DocumentStatus Status { get; set; } = DocumentStatus.Pending;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<DocumentSignature> Signatures { get; set; } = new List<DocumentSignature>();
}

public enum DocumentStatus
{
    Pending,    // Ожидает подписания
    Signed,     // Подписан
    Rejected,   // Отклонён
    Revoked     // Отозван отправителем
}

// ─── Подпись документа ───────────────────────────────────────────────────────
public class DocumentSignature
{
    public int Id { get; set; }

    public int DocumentId { get; set; }
    public Document Document { get; set; } = null!;

    public int UserId { get; set; }
    public User User { get; set; } = null!;

    /// <summary>SHA-256 хеш от (Phone + DocumentId + соль)</summary>
    public string SignatureHash { get; set; } = string.Empty;

    /// <summary>Код подтверждения, высланный на email</summary>
    public string? ConfirmationCode { get; set; }
    public bool IsConfirmed { get; set; } = false;

    public DateTime SignedAt { get; set; } = DateTime.UtcNow;
}
