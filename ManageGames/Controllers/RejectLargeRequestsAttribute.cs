using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace ManageGames.Controllers;

/// <summary>
/// Answers 413 (Payload Too Large) right away to a request that announces a larger body than
/// <paramref name="maxBytes"/>, before anything reads it. Otherwise the antiforgery check would be the first to
/// read the form and fail on it with a plain 400. [RequestSizeLimit] still covers requests without a length.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class RejectLargeRequestsAttribute(long maxBytes) : Attribute, IAuthorizationFilter
{
    public long MaxBytes => maxBytes;

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        if (context.HttpContext.Request.ContentLength > maxBytes)
        {
            context.Result = new StatusCodeResult(StatusCodes.Status413PayloadTooLarge);
        }
    }
}
