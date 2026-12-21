namespace CineMatch.Application.Common.Exceptions;

/// <summary>Signed in, but not allowed to do this.</summary>
public class ForbiddenException(string message) : AppException(message);

/// <summary>The password was right, but a moderator suspended the account.</summary>
public sealed class AccountSuspendedException() : ForbiddenException("This account is suspended.");
