using System.Security.Claims;
using Message_Backend.Domain.Exceptions;

namespace Message_Backend.Presentation.Helpers;

public static class ClaimsExtensions
{
    public static int GetUserId(this ClaimsPrincipal user)
    {
        var id = user.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(id, out var userId)
            ? userId
            : throw new AuthenticationFailedException("You are not logged in");
    }

    public static string GetUserName(this ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.Name) ?? "";
}
