namespace FlagmanDocs.DTOs;

// ─── Auth ────────────────────────────────────────────────────────────────────
public record RegisterRequest(
    string FullName,
    string Email,
    string Phone,
    string Password
);

public record LoginRequest(
    string Email,
    string Password
);

public record AuthResponse(
    string Token,
    int UserId,
    string FullName,
    string Email
);

// ─── Organization ────────────────────────────────────────────────────────────
public record CreateOrganizationRequest(
    string Name,
    string? Description
);

public record OrganizationDto(
    int Id,
    string Name,
    string? Description,
    string OwnerName,
    DateTime CreatedAt,
    int MemberCount
);

public record InviteRequest(string Email);

public record AcceptInviteRequest(string Token);

public record UpdateMemberRoleRequest(int UserId, string Role);

// ─── Department ──────────────────────────────────────────────────────────────
public record CreateDepartmentRequest(string Name);

public record DepartmentDto(
    int Id,
    string Name,
    int OrganizationId,
    int MemberCount
);

public record AddDepartmentMemberRequest(int UserId, string Role);

// ─── Document ────────────────────────────────────────────────────────────────
public record SendDocumentRequest(
    string Title,
    string Content,
    int? RecipientId,       // конкретный сотрудник
    int? DepartmentId       // или весь отдел
);

public record DocumentDto(
    int Id,
    string Title,
    string Content,
    string SenderName,
    string? RecipientName,
    string? DepartmentName,
    string Status,
    DateTime CreatedAt,
    List<SignatureDto> Signatures
);

public record SignatureDto(
    int UserId,
    string UserName,
    string SignatureHash,
    bool IsConfirmed,
    DateTime SignedAt
);

public record ConfirmSignatureRequest(string ConfirmationCode);
