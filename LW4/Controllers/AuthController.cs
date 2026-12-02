using System.Security.Claims;
using LW4.Dtos;
using LW4.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LW4.Controllers;

[ApiController]
[Route("api/auth")]
[Produces("application/json")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _auth;

    public AuthController(IAuthService auth) => _auth = auth;

    /// <summary>Реєстрація нового користувача (роль User, пароль зберігається як хеш).</summary>
    [HttpPost("register")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(UserResponseDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserResponseDto>> Register(RegisterDto dto)
    {
        var user = await _auth.RegisterAsync(dto);
        return CreatedAtAction(nameof(Me), null, user);
    }

    /// <summary>Вхід: перевірка облікових даних і видача пари access/refresh.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(TokenPairDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<TokenPairDto>> Login(LoginDto dto) => Ok(await _auth.LoginAsync(dto));

    /// <summary>Оновлення пари токенів за refresh-токеном (з ротацією).</summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(TokenPairDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<TokenPairDto>> Refresh(RefreshTokenDto dto) => Ok(await _auth.RefreshAsync(dto));

    /// <summary>Поточний користувач (з claims токена).</summary>
    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<UserResponseDto>> Me() =>
        Ok(await _auth.GetCurrentAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!));

    /// <summary>Зміна ролі користувача (лише Admin).</summary>
    [HttpPut("users/{id}/role")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<UserResponseDto>> ChangeRole(string id, ChangeRoleDto dto) =>
        Ok(await _auth.ChangeRoleAsync(id, dto.Role));
}
