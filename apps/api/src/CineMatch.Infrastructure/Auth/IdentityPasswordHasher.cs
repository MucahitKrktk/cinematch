using CineMatch.Domain.Users;
using Microsoft.AspNetCore.Identity;
using IPasswordHasher = CineMatch.Application.Abstractions.Auth.IPasswordHasher;

namespace CineMatch.Infrastructure.Auth;

/// <summary>PBKDF2 hashing via ASP.NET Core Identity's hasher (versioned format, safe to upgrade later).</summary>
public sealed class IdentityPasswordHasher : IPasswordHasher
{
    private readonly PasswordHasher<User> _hasher = new();

    public string Hash(string password) => _hasher.HashPassword(null!, password);

    public bool Verify(string passwordHash, string password) =>
        _hasher.VerifyHashedPassword(null!, passwordHash, password) != PasswordVerificationResult.Failed;
}
