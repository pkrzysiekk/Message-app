using System.ComponentModel.DataAnnotations;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Message_Backend.Application.Helpers;
using Message_Backend.Application.Interfaces.Repository;
using Message_Backend.Application.Interfaces.Services;
using Message_Backend.Domain.Entities;
using Message_Backend.Domain.Exceptions;
using Microsoft.IdentityModel.Tokens;

namespace Message_Backend.Application.Services;

public class AuthService : IAuthService
{
    private const string WrongCredentials = "Wrong username or password";
    private const string LockedOut = "Too many failed attempts. Try again in a few minutes.";

    private readonly IUserRepository _users;
    private readonly JwtKeyProvider _keys;

    public AuthService(IUserRepository users, JwtKeyProvider keys)
    {
        _users = users;
        _keys = keys;
    }

    public async Task<LoginResult> Login(string username, string password)
    {
        var user = await _users.GetByName(username)
                   ?? throw new AuthenticationFailedException(WrongCredentials);
        if (await _users.IsLockedOut(user))
            throw new AuthenticationFailedException(LockedOut);

        if (!await _users.CheckPassword(user, password))
        {
            await _users.RegisterFailedLogin(user);
            throw new AuthenticationFailedException(await _users.IsLockedOut(user) ? LockedOut : WrongCredentials);
        }

        await _users.ResetFailedLogins(user);
        var (token, expiresAt) = GenerateToken(user.Id, user.UserName!);
        return new LoginResult(user.Id, token, expiresAt);
    }

    public async Task Register(string username, string password, string email)
    {
        if (!new EmailAddressAttribute().IsValid(email))
            throw new InvalidRequestException("E-mail address is not valid");
        await _users.Create(new User { UserName = username.Trim(), Email = email.Trim() }, password);
    }

    public (string Token, DateTime ExpiresAt) GenerateToken(int userId, string username)
    {
        var options = _keys.Options;
        var expiresAt = DateTime.UtcNow.AddMinutes(options.MinutesBeforeExpiry);
        var handler = new JwtSecurityTokenHandler();
        var token = handler.CreateToken(new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity([
                new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                new Claim(ClaimTypes.Name, username),
            ]),
            Expires = expiresAt,
            Issuer = options.Issuer,
            Audience = options.Audience,
            SigningCredentials = new SigningCredentials(_keys.SigningKey, SecurityAlgorithms.RsaSha256),
        });
        return (handler.WriteToken(token), expiresAt);
    }
}
