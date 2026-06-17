using System.Security.Claims;
using FlagmanDocs.Data;
using FlagmanDocs.DTOs;
using FlagmanDocs.Models;
using FlagmanDocs.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FlagmanDocs.Controllers;

[ApiController]
[Route("api/organizations")]
[Authorize]
public class OrganizationsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IEmailService _email;

    public OrganizationsController(AppDbContext db, IEmailService email)
    {
        _db = db;
        _email = email;
    }

    private int CurrentUserId =>
        int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    // ── GET /api/organizations ─────────────────────────────────────────────
    /// <summary>Список организаций текущего пользователя</summary>
    [HttpGet]
    public async Task<IActionResult> GetMy()
    {
        var orgs = await _db.OrganizationMembers
            .Where(om => om.UserId == CurrentUserId)
            .Include(om => om.Organization)
                .ThenInclude(o => o.Owner)
            .Include(om => om.Organization)
                .ThenInclude(o => o.Members)
            .Select(om => new OrganizationDto(
                om.Organization.Id,
                om.Organization.Name,
                om.Organization.Description,
                om.Organization.Owner.FullName,
                om.Organization.CreatedAt,
                om.Organization.Members.Count
            ))
            .ToListAsync();

        return Ok(orgs);
    }

    // ── GET /api/organizations/{id} ────────────────────────────────────────
    /// <summary>Получить организацию по ID</summary>
    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var member = await _db.OrganizationMembers
            .FirstOrDefaultAsync(om => om.OrganizationId == id && om.UserId == CurrentUserId);
        if (member is null) return NotFound();

        var org = await _db.Organizations
            .Include(o => o.Owner)
            .Include(o => o.Members).ThenInclude(m => m.User)
            .Include(o => o.Departments)
            .FirstOrDefaultAsync(o => o.Id == id);

        if (org is null) return NotFound();

        return Ok(new
        {
            org.Id,
            org.Name,
            org.Description,
            Owner = org.Owner.FullName,
            org.CreatedAt,
            Members = org.Members.Select(m => new
            {
                m.User.Id,
                m.User.FullName,
                m.User.Email,
                Role = m.Role.ToString()
            }),
            Departments = org.Departments.Select(d => new { d.Id, d.Name })
        });
    }

    // ── POST /api/organizations ────────────────────────────────────────────
    /// <summary>Создать организацию</summary>
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateOrganizationRequest req)
    {
        var org = new Organization
        {
            Name = req.Name,
            Description = req.Description,
            OwnerId = CurrentUserId
        };
        _db.Organizations.Add(org);
        await _db.SaveChangesAsync();

        // Создатель автоматически становится Owner
        _db.OrganizationMembers.Add(new OrganizationMember
        {
            UserId = CurrentUserId,
            OrganizationId = org.Id,
            Role = OrganizationRole.Owner
        });
        await _db.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = org.Id }, new { org.Id, org.Name });
    }

    // ── DELETE /api/organizations/{id} ────────────────────────────────────
    /// <summary>Удалить организацию (только Owner)</summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        var member = await _db.OrganizationMembers
            .FirstOrDefaultAsync(om => om.OrganizationId == id && om.UserId == CurrentUserId);
        if (member?.Role != OrganizationRole.Owner)
            return Forbid();

        var org = await _db.Organizations.FindAsync(id);
        if (org is null) return NotFound();

        _db.Organizations.Remove(org);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    // ── POST /api/organizations/{id}/invite ───────────────────────────────
    /// <summary>Пригласить сотрудника по email</summary>
    [HttpPost("{id}/invite")]
    public async Task<IActionResult> Invite(int id, [FromBody] InviteRequest req)
    {
        var member = await _db.OrganizationMembers
            .FirstOrDefaultAsync(om => om.OrganizationId == id && om.UserId == CurrentUserId);
        if (member is null || member.Role == OrganizationRole.Employee)
            return Forbid();

        var org = await _db.Organizations.FindAsync(id);
        if (org is null) return NotFound();

        // Проверяем — не состоит ли уже в организации
        var existingUser = await _db.Users.FirstOrDefaultAsync(u => u.Email == req.Email);
        if (existingUser is not null)
        {
            var alreadyMember = await _db.OrganizationMembers
                .AnyAsync(om => om.OrganizationId == id && om.UserId == existingUser.Id);
            if (alreadyMember)
                return Conflict(new { message = "Пользователь уже состоит в организации." });
        }

        var invite = new Invitation
        {
            Email = req.Email,
            OrganizationId = id,
            Token = Guid.NewGuid().ToString("N")
        };
        _db.Invitations.Add(invite);
        await _db.SaveChangesAsync();

        await _email.SendInvitationAsync(req.Email, org.Name, invite.Token);

        return Ok(new { message = "Приглашение отправлено.", token = invite.Token });
    }

    // ── POST /api/organizations/accept-invite ─────────────────────────────
    /// <summary>Принять приглашение по токену</summary>
    [HttpPost("accept-invite")]
    public async Task<IActionResult> AcceptInvite([FromBody] AcceptInviteRequest req)
    {
        var invite = await _db.Invitations
            .Include(i => i.Organization)
            .FirstOrDefaultAsync(i => i.Token == req.Token && !i.IsAccepted);

        if (invite is null || invite.ExpiresAt < DateTime.UtcNow)
            return BadRequest(new { message = "Приглашение недействительно или истекло." });

        var alreadyMember = await _db.OrganizationMembers
            .AnyAsync(om => om.OrganizationId == invite.OrganizationId && om.UserId == CurrentUserId);
        if (alreadyMember)
            return Conflict(new { message = "Вы уже состоите в этой организации." });

        _db.OrganizationMembers.Add(new OrganizationMember
        {
            UserId = CurrentUserId,
            OrganizationId = invite.OrganizationId,
            Role = OrganizationRole.Employee
        });

        invite.IsAccepted = true;
        await _db.SaveChangesAsync();

        return Ok(new { message = $"Вы вступили в организацию «{invite.Organization.Name}»." });
    }

    // ── PUT /api/organizations/{id}/members/role ──────────────────────────
    /// <summary>Изменить роль участника (Owner/Admin)</summary>
    [HttpPut("{id}/members/role")]
    public async Task<IActionResult> UpdateMemberRole(int id, [FromBody] UpdateMemberRoleRequest req)
    {
        var currentMember = await _db.OrganizationMembers
            .FirstOrDefaultAsync(om => om.OrganizationId == id && om.UserId == CurrentUserId);
        if (currentMember?.Role != OrganizationRole.Owner && currentMember?.Role != OrganizationRole.Admin)
            return Forbid();

        var targetMember = await _db.OrganizationMembers
            .FirstOrDefaultAsync(om => om.OrganizationId == id && om.UserId == req.UserId);
        if (targetMember is null) return NotFound();

        if (!Enum.TryParse<OrganizationRole>(req.Role, true, out var newRole))
            return BadRequest(new { message = "Неверная роль. Допустимые значения: Owner, Admin, Employee." });

        targetMember.Role = newRole;
        await _db.SaveChangesAsync();
        return Ok(new { message = "Роль обновлена." });
    }

    // ── DELETE /api/organizations/{id}/members/{userId} ───────────────────
    /// <summary>Удалить участника из организации</summary>
    [HttpDelete("{id}/members/{userId}")]
    public async Task<IActionResult> RemoveMember(int id, int userId)
    {
        var currentMember = await _db.OrganizationMembers
            .FirstOrDefaultAsync(om => om.OrganizationId == id && om.UserId == CurrentUserId);
        if (currentMember?.Role == OrganizationRole.Employee && CurrentUserId != userId)
            return Forbid();

        var targetMember = await _db.OrganizationMembers
            .FirstOrDefaultAsync(om => om.OrganizationId == id && om.UserId == userId);
        if (targetMember is null) return NotFound();

        _db.OrganizationMembers.Remove(targetMember);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}
