using System.Security.Claims;
using FlagmanDocs.Data;
using FlagmanDocs.DTOs;
using FlagmanDocs.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FlagmanDocs.Controllers;

[ApiController]
[Route("api/organizations/{orgId}/departments")]
[Authorize]
public class DepartmentsController : ControllerBase
{
    private readonly AppDbContext _db;

    public DepartmentsController(AppDbContext db) => _db = db;

    private int CurrentUserId =>
        int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private async Task<OrganizationMember?> GetOrgMember(int orgId) =>
        await _db.OrganizationMembers
            .FirstOrDefaultAsync(om => om.OrganizationId == orgId && om.UserId == CurrentUserId);

    // ── GET /api/organizations/{orgId}/departments ─────────────────────────
    /// <summary>Список отделов организации</summary>
    [HttpGet]
    public async Task<IActionResult> GetAll(int orgId)
    {
        if (await GetOrgMember(orgId) is null) return Forbid();

        var deps = await _db.Departments
            .Where(d => d.OrganizationId == orgId)
            .Include(d => d.Members)
            .Select(d => new DepartmentDto(d.Id, d.Name, orgId, d.Members.Count))
            .ToListAsync();

        return Ok(deps);
    }

    // ── GET /api/organizations/{orgId}/departments/{id} ───────────────────
    /// <summary>Получить отдел с участниками</summary>
    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int orgId, int id)
    {
        if (await GetOrgMember(orgId) is null) return Forbid();

        var dep = await _db.Departments
            .Include(d => d.Members).ThenInclude(m => m.User)
            .FirstOrDefaultAsync(d => d.Id == id && d.OrganizationId == orgId);

        if (dep is null) return NotFound();

        return Ok(new
        {
            dep.Id,
            dep.Name,
            dep.OrganizationId,
            Members = dep.Members.Select(m => new
            {
                m.User.Id,
                m.User.FullName,
                m.User.Email,
                Role = m.Role.ToString()
            })
        });
    }

    // ── POST /api/organizations/{orgId}/departments ────────────────────────
    /// <summary>Создать отдел (Owner / Admin)</summary>
    [HttpPost]
    public async Task<IActionResult> Create(int orgId, [FromBody] CreateDepartmentRequest req)
    {
        var member = await GetOrgMember(orgId);
        if (member?.Role == OrganizationRole.Employee) return Forbid();

        var dep = new Department { Name = req.Name, OrganizationId = orgId };
        _db.Departments.Add(dep);
        await _db.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { orgId, id = dep.Id },
            new DepartmentDto(dep.Id, dep.Name, orgId, 0));
    }

    // ── DELETE /api/organizations/{orgId}/departments/{id} ────────────────
    /// <summary>Удалить отдел</summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int orgId, int id)
    {
        var member = await GetOrgMember(orgId);
        if (member?.Role == OrganizationRole.Employee) return Forbid();

        var dep = await _db.Departments.FirstOrDefaultAsync(d => d.Id == id && d.OrganizationId == orgId);
        if (dep is null) return NotFound();

        _db.Departments.Remove(dep);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    // ── POST /api/organizations/{orgId}/departments/{id}/members ──────────
    /// <summary>Добавить сотрудника в отдел и назначить роль</summary>
    [HttpPost("{id}/members")]
    public async Task<IActionResult> AddMember(int orgId, int id, [FromBody] AddDepartmentMemberRequest req)
    {
        var currentMember = await GetOrgMember(orgId);
        if (currentMember?.Role == OrganizationRole.Employee) return Forbid();

        // Проверяем, что добавляемый — участник организации
        var targetOrgMember = await _db.OrganizationMembers
            .FirstOrDefaultAsync(om => om.OrganizationId == orgId && om.UserId == req.UserId);
        if (targetOrgMember is null)
            return BadRequest(new { message = "Пользователь не состоит в данной организации." });

        var already = await _db.DepartmentMembers
            .AnyAsync(dm => dm.DepartmentId == id && dm.UserId == req.UserId);
        if (already)
            return Conflict(new { message = "Пользователь уже состоит в этом отделе." });

        if (!Enum.TryParse<DepartmentRole>(req.Role, true, out var role))
            return BadRequest(new { message = "Неверная роль. Допустимые значения: Head, Employee." });

        _db.DepartmentMembers.Add(new DepartmentMember
        {
            UserId = req.UserId,
            DepartmentId = id,
            Role = role
        });
        await _db.SaveChangesAsync();
        return Ok(new { message = "Сотрудник добавлен в отдел." });
    }

    // ── DELETE /api/organizations/{orgId}/departments/{id}/members/{userId}
    /// <summary>Убрать сотрудника из отдела</summary>
    [HttpDelete("{id}/members/{userId}")]
    public async Task<IActionResult> RemoveMember(int orgId, int id, int userId)
    {
        var currentMember = await GetOrgMember(orgId);
        if (currentMember?.Role == OrganizationRole.Employee && CurrentUserId != userId)
            return Forbid();

        var dm = await _db.DepartmentMembers
            .FirstOrDefaultAsync(dm => dm.DepartmentId == id && dm.UserId == userId);
        if (dm is null) return NotFound();

        _db.DepartmentMembers.Remove(dm);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}
