using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using ManageGames.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace ManageGames.Controllers;

/// <summary>The public pages. Everything else requires a signed-in user.</summary>
[AllowAnonymous]
public sealed class HomeController : Controller
{
    /// <summary>The start page hosts the login form; signed-in users go straight to their games.</summary>
    public IActionResult Index()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction(nameof(GamesController.Index), "Games");
        }
        return View();
    }

    public IActionResult Privacy()
    {
        return View();
    }

    /// <summary>
    /// Friendly page for error status codes without a body (404 and the like), re-executed by the status code
    /// pages middleware with the original method, hence the ignored antiforgery token. The code comes from the
    /// middleware, not from model binding: that reads the original request's form too, and binds nothing at all
    /// when the form is what went wrong, e.g. a broken or too large one.
    /// </summary>
    [AllowPendingPasswordChange]
    [IgnoreAntiforgeryToken]
    [SuppressMessage("Security", "S4502", Justification = "Read-only error page.")]
    public IActionResult HttpStatus()
    {
        return View(HttpContext.Features.Get<IStatusCodeReExecuteFeature>()?.OriginalStatusCode ?? Response.StatusCode);
    }

    /// <summary>
    /// Page for unhandled exceptions outside of development, re-executed by the exception handler with the original
    /// method like <see cref="HttpStatus"/>.
    /// </summary>
    [AllowPendingPasswordChange]
    [IgnoreAntiforgeryToken]
    [SuppressMessage("Security", "S4502", Justification = "Read-only error page.")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
