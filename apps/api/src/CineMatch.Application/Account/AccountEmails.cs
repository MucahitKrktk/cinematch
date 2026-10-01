using CineMatch.Application.Abstractions.Email;

namespace CineMatch.Application.Account;

internal static class AccountEmails
{
    public static EmailMessage PasswordReset(string to, string displayName, string link, TimeSpan lifetime) => new(
        to,
        "CineMatch — Şifre sıfırlama",
        $"""
        Merhaba {displayName},

        CineMatch hesabın için bir şifre sıfırlama isteği aldık. Yeni şifre belirlemek için aşağıdaki bağlantıyı aç:

        {link}

        Bağlantı {(int)Math.Ceiling(lifetime.TotalMinutes)} dakika geçerlidir ve yalnızca bir kez kullanılabilir.

        Bu isteği sen yapmadıysan bu e-postayı yok sayabilirsin; şifren değişmeyecek.
        """);

    public static EmailMessage PasswordChanged(string to, string displayName) => new(
        to,
        "CineMatch — Şifren değiştirildi",
        $"""
        Merhaba {displayName},

        CineMatch hesabının şifresi az önce değiştirildi ve diğer oturumların kapatıldı.

        Bu değişikliği sen yapmadıysan hemen "Şifremi unuttum" ile şifreni yenile.
        """);
}
