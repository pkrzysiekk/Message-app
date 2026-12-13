using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace Message_Backend.Presentation.Helpers;

/// <summary>
/// One definition of the auth cookie, used for setting, refreshing and deleting it
/// (a delete with different options is ignored by browsers).
/// SameSite is configurable: "None" when the frontend runs on another origin (ng serve),
/// "Lax" when frontend and API share one origin behind the reverse proxy (Docker).
/// </summary>
public class AuthCookie
{
    public const string Name = "token";
    private readonly SameSiteMode _sameSite;

    public AuthCookie(IConfiguration configuration)
    {
        _sameSite = Enum.TryParse<SameSiteMode>(configuration["Auth:CookieSameSite"], true, out var mode)
            ? mode
            : SameSiteMode.None;
    }

    private CookieOptions Options(DateTimeOffset? expires) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = _sameSite,
        Path = "/",
        Expires = expires,
    };

    public void Set(HttpResponse response, string token, DateTime expiresAt) =>
        response.Cookies.Append(Name, token, Options(expiresAt));

    public void Delete(HttpResponse response) => response.Cookies.Delete(Name, Options(null));
}
