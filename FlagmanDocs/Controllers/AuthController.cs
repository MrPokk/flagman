using FlagmanDocs.Data;
using FlagmanDocs.DTOs;
using FlagmanDocs.Models;
using FlagmanDocs.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FlagmanDocs.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IJwtService _jwt;

    public AuthController(AppDbContext db, IJwtService jwt)
    {
        _db = db;
        _jwt = jwt;
    }

    /// <summary>Регистрация нового пользователя</summary>
    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterRequest req)
    {
        // Проверяем уникальность email и телефона
        if (await _db.Users.AnyAsync(u => u.Email == req.Email))
            return Conflict(new { message = "Пользователь с таким email уже существует." });

        if (await _db.Users.AnyAsync(u => u.Phone == req.Phone))
            return Conflict(new { message = "Пользователь с таким номером телефона уже существует." });

        var user = new User
        {
            FullName = req.FullName,
            Email = req.Email,
            Phone = req.Phone,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.Password)
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        var token = _jwt.GenerateToken(user);
        return Ok(new AuthResponse(token, user.Id, user.FullName, user.Email));
    }

    /// <summary>Вход в систему</summary>
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest req)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == req.Email);
        if (user is null || !BCrypt.Net.BCrypt.Verify(req.Password, user.PasswordHash))
            return Unauthorized(new { message = "Неверный email или пароль." });

        var token = _jwt.GenerateToken(user);
        return Ok(new AuthResponse(token, user.Id, user.FullName, user.Email));
    }
}
