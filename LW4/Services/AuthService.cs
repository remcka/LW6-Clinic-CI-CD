using System.Security.Claims;
using AutoMapper;
using LW4.Dtos;
using LW4.Exceptions;
using LW4.Models;
using LW4.Repositories;
using Microsoft.AspNetCore.Identity;

namespace LW4.Services;

public interface IAuthService
{
    Task<UserResponseDto> RegisterAsync(RegisterDto dto);
    Task<TokenPairDto> LoginAsync(LoginDto dto);
    Task<TokenPairDto> RefreshAsync(RefreshTokenDto dto);
    Task<UserResponseDto> GetCurrentAsync(string userId);
    Task<UserResponseDto> ChangeRoleAsync(string userId, UserRole role);
}

public class AuthService : IAuthService
{
    private readonly IUserRepository _users;
    private readonly ITokenService _tokens;
    private readonly IPasswordHasher<User> _hasher;
    private readonly IMapper _mapper;

    public AuthService(IUserRepository users, ITokenService tokens, IPasswordHasher<User> hasher, IMapper mapper)
    {
        _users = users;
        _tokens = tokens;
        _hasher = hasher;
        _mapper = mapper;
    }

    public async Task<UserResponseDto> RegisterAsync(RegisterDto dto)
    {
        var email = dto.Email.Trim().ToLowerInvariant();
        if (await _users.GetByEmailAsync(email) != null)
            throw new ConflictException($"Користувач з email {email} уже зареєстрований.");

        var user = _mapper.Map<User>(dto);
        user.Email = email;
        user.Role = UserRole.User; // самостійна реєстрація — лише роль User
        user.PasswordHash = _hasher.HashPassword(user, dto.Password);
        await _users.CreateAsync(user);

        return _mapper.Map<UserResponseDto>(user);
    }

    public async Task<TokenPairDto> LoginAsync(LoginDto dto)
    {
        var user = await _users.GetByEmailAsync(dto.Email);
        if (user == null ||
            _hasher.VerifyHashedPassword(user, user.PasswordHash, dto.Password) == PasswordVerificationResult.Failed)
            throw new UnauthorizedException("Невірний email або пароль.");

        return await IssueTokenPairAsync(user);
    }

    public async Task<TokenPairDto> RefreshAsync(RefreshTokenDto dto)
    {
        var principal = _tokens.GetPrincipalFromExpiredToken(dto.AccessToken)
                        ?? throw new UnauthorizedException("Access-токен недійсний (підпис/issuer/audience).");

        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier)
                     ?? throw new UnauthorizedException("У токені відсутній ідентифікатор користувача.");

        var user = await _users.GetByIdAsync(userId)
                   ?? throw new UnauthorizedException("Користувача з токена не знайдено.");

        if (user.RefreshToken == null || user.RefreshToken != dto.RefreshToken)
            throw new UnauthorizedException("Refresh-токен не належить користувачу або вже був використаний.");

        if (user.RefreshTokenExpiresAt == null || user.RefreshTokenExpiresAt <= DateTime.UtcNow)
            throw new UnauthorizedException("Термін дії refresh-токена минув. Увійдіть знову.");

        // Ротація: старий refresh-токен замінюється новим і більше не діє
        return await IssueTokenPairAsync(user);
    }

    public async Task<UserResponseDto> GetCurrentAsync(string userId)
    {
        var user = await _users.GetByIdAsync(userId) ?? throw new NotFoundException("Користувача", userId);
        return _mapper.Map<UserResponseDto>(user);
    }

    public async Task<UserResponseDto> ChangeRoleAsync(string userId, UserRole role)
    {
        var user = await _users.GetByIdAsync(userId) ?? throw new NotFoundException("Користувача", userId);
        user.Role = role;
        await _users.UpdateAsync(user.Id, user);
        return _mapper.Map<UserResponseDto>(user);
    }

    private async Task<TokenPairDto> IssueTokenPairAsync(User user)
    {
        var (access, accessExp) = _tokens.GenerateAccessToken(user);
        var (refresh, refreshExp) = _tokens.GenerateRefreshToken();

        user.RefreshToken = refresh;
        user.RefreshTokenExpiresAt = refreshExp;
        await _users.UpdateAsync(user.Id, user);

        return new TokenPairDto
        {
            AccessToken = access,
            AccessTokenExpiresAt = accessExp,
            RefreshToken = refresh,
            RefreshTokenExpiresAt = refreshExp
        };
    }
}
