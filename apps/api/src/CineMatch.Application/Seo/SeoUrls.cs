using CineMatch.Application.Account;
using Microsoft.Extensions.Options;

namespace CineMatch.Application.Seo;

/// <summary>Absolute public URLs. The address is the configured public web address, never the request's Host header.</summary>
public sealed class SeoUrls(IOptions<AccountOptions> account)
{
    private readonly string _baseUrl = account.Value.PublicWebUrl.TrimEnd('/');

    public string Absolute(string path) => _baseUrl + path;
}
