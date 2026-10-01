namespace CineMatch.Application.Common.Exceptions;

/// <summary>Expected, user-facing failures. Mapped to HTTP responses by the API's global exception handler.</summary>
public abstract class AppException(string message) : Exception(message);

public sealed class NotFoundException(string resource, object key)
    : AppException($"{resource} '{key}' was not found.");

public sealed class ConflictException(string message) : AppException(message);

/// <summary>Too many failed sign-ins for one account (from any number of addresses); retry after <see cref="RetryAfter"/>.</summary>
public sealed class TooManyAttemptsException(TimeSpan retryAfter) : AppException("Too many sign-in attempts. Try again later.")
{
    public TimeSpan RetryAfter { get; } = retryAfter;
}

public sealed class AuthenticationFailedException(string message = "Invalid credentials.") : AppException(message);
