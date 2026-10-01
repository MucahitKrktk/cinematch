using CineMatch.Application.Account;
using CineMatch.Domain.Users;

namespace CineMatch.UnitTests.Application;

public sealed class AccountValidatorTests
{
    [Theory]
    [InlineData("N3wPassword", true)]
    [InlineData("short1", false)] // < 8
    [InlineData("nodigitshere", false)]
    [InlineData("12345678", false)] // no letter
    public void Reset_applies_the_registration_password_rules(string password, bool valid) =>
        Assert.Equal(valid, new ResetPasswordRequestValidator().Validate(new ResetPasswordRequest("token", password)).IsValid);

    [Fact]
    public void Reset_needs_a_token_of_sane_length()
    {
        var validator = new ResetPasswordRequestValidator();
        Assert.False(validator.Validate(new ResetPasswordRequest("", "N3wPassword")).IsValid);
        Assert.False(validator.Validate(new ResetPasswordRequest(new string('a', 257), "N3wPassword")).IsValid);
    }

    [Fact]
    public void A_changed_password_must_differ_from_the_current_one()
    {
        var validator = new ChangePasswordRequestValidator();
        Assert.True(validator.Validate(new ChangePasswordRequest("Passw0rd!", "N3wPassword")).IsValid);
        Assert.False(validator.Validate(new ChangePasswordRequest("Passw0rd!", "Passw0rd!")).IsValid);
        Assert.False(validator.Validate(new ChangePasswordRequest("", "N3wPassword")).IsValid);
    }

    [Theory]
    [InlineData("Ay", true)]
    [InlineData("A", false)]
    [InlineData("", false)]
    public void Display_name_follows_the_registration_length_rule(string name, bool valid) =>
        Assert.Equal(valid, new UpdateProfileRequestValidator().Validate(new UpdateProfileRequest(name)).IsValid);

    [Fact]
    public void Forgot_password_needs_a_well_formed_address() =>
        Assert.Equal([true, false, false],
        [
            new ForgotPasswordRequestValidator().Validate(new ForgotPasswordRequest("a@b.co")).IsValid,
            new ForgotPasswordRequestValidator().Validate(new ForgotPasswordRequest("nope")).IsValid,
            new ForgotPasswordRequestValidator().Validate(new ForgotPasswordRequest("")).IsValid,
        ]);
}

public sealed class PasswordResetTokenTests
{
    private static readonly DateTime Now = new(2026, 10, 1, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void A_token_is_usable_until_it_expires_and_exactly_once()
    {
        var token = PasswordResetToken.Issue(Guid.NewGuid(), "hash", Now, TimeSpan.FromMinutes(60));

        Assert.True(token.IsUsable(Now));
        Assert.True(token.IsUsable(Now.AddMinutes(59)));
        Assert.False(token.IsUsable(Now.AddMinutes(60)));

        token.MarkUsed(Now.AddMinutes(1));
        Assert.False(token.IsUsable(Now.AddMinutes(2)));
        Assert.Equal(Now.AddMinutes(1), token.UsedAtUtc); // the first use time is kept
        token.MarkUsed(Now.AddMinutes(30));
        Assert.Equal(Now.AddMinutes(1), token.UsedAtUtc);
    }

    [Fact]
    public void Changing_the_display_name_refreshes_the_search_text()
    {
        var user = User.Create("a@b.co", "Eski Ad", "hash");
        user.ChangeDisplayName("  Şule Yılmaz ");

        Assert.Equal("Şule Yılmaz", user.DisplayName);
        Assert.Equal(CineMatch.Domain.Common.SearchText.Normalize("Şule Yılmaz"), user.SearchText);
    }
}
