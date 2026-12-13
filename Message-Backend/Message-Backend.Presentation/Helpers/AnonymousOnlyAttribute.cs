using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Message_Backend.Presentation.Helpers;

/// <summary>Rejects the request when the caller is already logged in.</summary>
public class AnonymousOnlyAttribute : Attribute, IAuthorizationFilter
{
    public void OnAuthorization(AuthorizationFilterContext context)
    {
        if (context.HttpContext.User.Identity?.IsAuthenticated == true)
            context.Result = new ConflictObjectResult(new { error = "You are already logged in" });
    }
}
