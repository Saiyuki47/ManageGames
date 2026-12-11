using ManageGames.Helpers;

namespace ManageGames.Auth;

/// <summary>
/// Security events (OWASP: log authentication and account changes), as source-generated log messages.
/// Never log passwords, not even generated one-time passwords (those go to the console, see
/// <see cref="Services.IOperatorConsole"/>), nor the username typed for an account that doesn't exist: it may be
/// a password typed into the wrong field. The texts are <see cref="LogText"/>s, so control characters in names
/// or request paths can't fake log lines.
/// </summary>
public static partial class SecurityLog
{
    [LoggerMessage(EventId = 1000, Level = LogLevel.Information, Message = "User '{Username}' logged in from {RemoteIp}.")]
    public static partial void LoginSucceeded(this ILogger logger, LogText username, LogText remoteIp);

    [LoggerMessage(EventId = 1001, Level = LogLevel.Warning, Message = "Failed login for '{Username}' from {RemoteIp}.")]
    public static partial void LoginFailed(this ILogger logger, LogText username, LogText remoteIp);

    [LoggerMessage(EventId = 1002, Level = LogLevel.Warning, Message = "Login for '{Username}' from {RemoteIp} refused: the account is locked after too many failed attempts.")]
    public static partial void LoginLockedOut(this ILogger logger, LogText username, LogText remoteIp);

    [LoggerMessage(EventId = 1003, Level = LogLevel.Warning, Message = "Rate limit hit on {Path} by {RemoteIp}.")]
    public static partial void RateLimited(this ILogger logger, LogText path, LogText remoteIp);

    [LoggerMessage(EventId = 1004, Level = LogLevel.Information, Message = "User '{Username}' logged out.")]
    public static partial void LoggedOut(this ILogger logger, LogText username);

    [LoggerMessage(EventId = 1005, Level = LogLevel.Warning, Message = "Failed login for a username that doesn't exist, from {RemoteIp}.")]
    public static partial void LoginFailedForUnknownUser(this ILogger logger, LogText remoteIp);

    [LoggerMessage(EventId = 1010, Level = LogLevel.Information, Message = "User '{Username}' changed their password.")]
    public static partial void PasswordChanged(this ILogger logger, LogText username);

    [LoggerMessage(EventId = 1011, Level = LogLevel.Warning, Message = "User '{Username}' entered a wrong current password while changing it.")]
    public static partial void PasswordChangeRejected(this ILogger logger, LogText username);

    [LoggerMessage(EventId = 1020, Level = LogLevel.Information, Message = "Admin '{Admin}' created user '{Username}' (admin: {IsAdmin}).")]
    public static partial void UserCreated(this ILogger logger, LogText admin, LogText username, bool isAdmin);

    [LoggerMessage(EventId = 1021, Level = LogLevel.Information, Message = "Admin '{Admin}' reset the password of '{Username}'.")]
    public static partial void PasswordReset(this ILogger logger, LogText admin, LogText username);

    [LoggerMessage(EventId = 1022, Level = LogLevel.Information, Message = "Admin '{Admin}' deleted user '{Username}'.")]
    public static partial void UserDeleted(this ILogger logger, LogText admin, LogText username);

    [LoggerMessage(EventId = 1030, Level = LogLevel.Warning, Message = "Created the initial admin account '{Username}'; its one-time password was printed to the console.")]
    public static partial void InitialAdminCreated(this ILogger logger, LogText username);

    [LoggerMessage(EventId = 1031, Level = LogLevel.Warning, Message = "The password of '{Username}' was reset from the command line; the one-time password was printed to the console.")]
    public static partial void OneTimePasswordIssued(this ILogger logger, LogText username);

    [LoggerMessage(EventId = 1032, Level = LogLevel.Error, Message = "There is no user '{Username}'; no password was reset.")]
    public static partial void PasswordResetUserNotFound(this ILogger logger, LogText username);

    [LoggerMessage(EventId = 1033, Level = LogLevel.Warning, Message = "The username '{Username}' couldn't be brought in line with the current lookup rules: {Errors} If another account's name looks the same, delete one of the two; until then this account can't log in.")]
    public static partial void UsernameNotUpdated(this ILogger logger, LogText username, LogText errors);
}
