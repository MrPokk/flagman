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
[Route("api/documents")]
[Authorize]
public class DocumentsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ISignatureService _sig;
    private readonly IEmailService _email;

    public DocumentsController(AppDbContext db, ISignatureService sig, IEmailService email)
    {
        _db = db;
        _sig = sig;
        _email = email;
    }

    private int CurrentUserId =>
        int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    // ── GET /api/documents/inbox ───────────────────────────────────────────
    /// <summary>Входящие документы (адресованные мне или моим отделам)</summary>
    [HttpGet("inbox")]
    public async Task<IActionResult> Inbox()
    {
        var myDeptIds = await _db.DepartmentMembers
            .Where(dm => dm.UserId == CurrentUserId)
            .Select(dm => dm.DepartmentId)
            .ToListAsync();

        var docs = await _db.Documents
            .Where(d =>
                d.RecipientId == CurrentUserId ||
                (d.DepartmentId != null && myDeptIds.Contains(d.DepartmentId.Value)))
            .Include(d => d.Sender)
            .Include(d => d.Recipient)
            .Include(d => d.Department)
            .Include(d => d.Signatures).ThenInclude(s => s.User)
            .OrderByDescending(d => d.CreatedAt)
            .ToListAsync();

        return Ok(docs.Select(MapToDto));
    }

    // ── GET /api/documents/outbox ──────────────────────────────────────────
    /// <summary>Исходящие документы (отправленные мной)</summary>
    [HttpGet("outbox")]
    public async Task<IActionResult> Outbox()
    {
        var docs = await _db.Documents
            .Where(d => d.SenderId == CurrentUserId)
            .Include(d => d.Sender)
            .Include(d => d.Recipient)
            .Include(d => d.Department)
            .Include(d => d.Signatures).ThenInclude(s => s.User)
            .OrderByDescending(d => d.CreatedAt)
            .ToListAsync();

        return Ok(docs.Select(MapToDto));
    }

    // ── GET /api/documents/{id} ────────────────────────────────────────────
    /// <summary>Получить документ по ID</summary>
    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var doc = await _db.Documents
            .Include(d => d.Sender)
            .Include(d => d.Recipient)
            .Include(d => d.Department)
            .Include(d => d.Signatures).ThenInclude(s => s.User)
            .FirstOrDefaultAsync(d => d.Id == id);

        if (doc is null) return NotFound();

        // Доступ: отправитель, получатель или участник отдела
        if (!await HasAccess(doc)) return Forbid();

        return Ok(MapToDto(doc));
    }

    // ── POST /api/documents ────────────────────────────────────────────────
    /// <summary>Отправить документ сотруднику или целому отделу</summary>
    [HttpPost]
    public async Task<IActionResult> Send([FromBody] SendDocumentRequest req)
    {
        if (req.RecipientId is null && req.DepartmentId is null)
            return BadRequest(new { message = "Укажите получателя (RecipientId) или отдел (DepartmentId)." });

        if (req.RecipientId is not null && req.DepartmentId is not null)
            return BadRequest(new { message = "Укажите только одно: получателя или отдел." });

        var sender = await _db.Users.FindAsync(CurrentUserId);
        if (sender is null) return Unauthorized();

        var doc = new Document
        {
            Title = req.Title,
            Content = req.Content,
            SenderId = CurrentUserId,
            RecipientId = req.RecipientId,
            DepartmentId = req.DepartmentId
        };
        _db.Documents.Add(doc);
        await _db.SaveChangesAsync();

        // Уведомление получателю(ям)
        if (req.RecipientId is not null)
        {
            var recipient = await _db.Users.FindAsync(req.RecipientId);
            if (recipient is not null)
                await _email.SendDocumentNotificationAsync(
                    recipient.Email, recipient.FullName, doc.Title, sender.FullName);
        }
        else
        {
            var deptMembers = await _db.DepartmentMembers
                .Where(dm => dm.DepartmentId == req.DepartmentId)
                .Include(dm => dm.User)
                .ToListAsync();

            foreach (var m in deptMembers)
                await _email.SendDocumentNotificationAsync(
                    m.User.Email, m.User.FullName, doc.Title, sender.FullName);
        }

        return CreatedAtAction(nameof(GetById), new { id = doc.Id }, new { doc.Id, doc.Title });
    }

    // ── POST /api/documents/{id}/sign ─────────────────────────────────────
    /// <summary>
    /// Подписать документ.
    /// Генерирует SHA-256(phone:documentId:salt), сохраняет подпись
    /// и отправляет 6-значный код подтверждения на email.
    /// </summary>
    [HttpPost("{id}/sign")]
    public async Task<IActionResult> Sign(int id)
    {
        var doc = await _db.Documents
            .Include(d => d.Signatures)
            .FirstOrDefaultAsync(d => d.Id == id);
        if (doc is null) return NotFound();
        if (!await HasAccess(doc)) return Forbid();
        if (doc.Status == DocumentStatus.Revoked)
            return BadRequest(new { message = "Документ отозван." });

        var user = await _db.Users.FindAsync(CurrentUserId);
        if (user is null) return Unauthorized();

        var already = doc.Signatures.Any(s => s.UserId == CurrentUserId);
        if (already)
            return Conflict(new { message = "Вы уже подписали этот документ." });

        // Генерируем подпись на основе номера телефона
        var hash = _sig.GenerateSignature(user.Phone, doc.Id);
        var code = _sig.GenerateConfirmationCode();

        var signature = new DocumentSignature
        {
            DocumentId = doc.Id,
            UserId = CurrentUserId,
            SignatureHash = hash,
            ConfirmationCode = code,
            IsConfirmed = false
        };
        _db.DocumentSignatures.Add(signature);

        // Если документ адресован конкретному человеку — меняем статус
        if (doc.RecipientId == CurrentUserId)
            doc.Status = DocumentStatus.Signed;

        await _db.SaveChangesAsync();

        // Отправляем код подтверждения на email
        await _email.SendConfirmationCodeAsync(user.Email, user.FullName, code, doc.Title);

        return Ok(new
        {
            message = "Подпись создана. Код подтверждения отправлен на ваш email.",
            signatureHash = hash
        });
    }

    // ── POST /api/documents/{id}/confirm ──────────────────────────────────
    /// <summary>Подтвердить подписание кодом из email</summary>
    [HttpPost("{id}/confirm")]
    public async Task<IActionResult> Confirm(int id, [FromBody] ConfirmSignatureRequest req)
    {
        var signature = await _db.DocumentSignatures
            .FirstOrDefaultAsync(s => s.DocumentId == id && s.UserId == CurrentUserId);

        if (signature is null)
            return NotFound(new { message = "Подпись не найдена. Сначала подпишите документ." });
        if (signature.IsConfirmed)
            return Conflict(new { message = "Подпись уже подтверждена." });
        if (signature.ConfirmationCode != req.ConfirmationCode)
            return BadRequest(new { message = "Неверный код подтверждения." });

        signature.IsConfirmed = true;
        signature.ConfirmationCode = null; // очищаем код после использования
        await _db.SaveChangesAsync();

        return Ok(new { message = "Подпись подтверждена." });
    }

    // ── POST /api/documents/{id}/revoke ───────────────────────────────────
    /// <summary>Отозвать документ (только отправитель)</summary>
    [HttpPost("{id}/revoke")]
    public async Task<IActionResult> Revoke(int id)
    {
        var doc = await _db.Documents.FirstOrDefaultAsync(d => d.Id == id);
        if (doc is null) return NotFound();
        if (doc.SenderId != CurrentUserId) return Forbid();
        if (doc.Status == DocumentStatus.Signed)
            return BadRequest(new { message = "Нельзя отозвать уже подписанный документ." });

        doc.Status = DocumentStatus.Revoked;
        await _db.SaveChangesAsync();
        return Ok(new { message = "Документ отозван." });
    }

    // ─── helpers ──────────────────────────────────────────────────────────
    private async Task<bool> HasAccess(Document doc)
    {
        if (doc.SenderId == CurrentUserId) return true;
        if (doc.RecipientId == CurrentUserId) return true;
        if (doc.DepartmentId is not null)
        {
            return await _db.DepartmentMembers
                .AnyAsync(dm => dm.DepartmentId == doc.DepartmentId && dm.UserId == CurrentUserId);
        }
        return false;
    }

    private static DocumentDto MapToDto(Document d) => new(
        d.Id,
        d.Title,
        d.Content,
        d.Sender?.FullName ?? "",
        d.Recipient?.FullName,
        d.Department?.Name,
        d.Status.ToString(),
        d.CreatedAt,
        d.Signatures.Select(s => new SignatureDto(
            s.UserId,
            s.User?.FullName ?? "",
            s.SignatureHash,
            s.IsConfirmed,
            s.SignedAt
        )).ToList()
    );
}
