using CineMatch.Application.Auth;

namespace CineMatch.UnitTests.Application;

public sealed class RegisterRequestValidatorTests
{
    private readonly RegisterRequestValidator _validator = new();

    [Fact]
    public void Accepts_valid_request() =>
        Assert.True(_validator.Validate(new RegisterRequest("mert@example.com", "Mert", "Passw0rd")).IsValid);

    [Theory]
    [InlineData("not-an-email", "Mert", "Passw0rd")]
    [InlineData("mert@example.com", "M", "Passw0rd")]
    [InlineData("mert@example.com", "Mert", "password")]
    [InlineData("mert@example.com", "Mert", "12345678")]
    [InlineData("mert@example.com", "Mert", "Pw0")]
    public void Rejects_invalid_request(string email, string displayName, string password) =>
        Assert.False(_validator.Validate(new RegisterRequest(email, displayName, password)).IsValid);
}
