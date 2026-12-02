using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace ZapDemo.Tests;

/// <summary>
/// Pengujian CEPAT (tanpa Docker): memeriksa hal yang sama dengan temuan ZAP,
/// langsung dari kode C#. Aplikasi dijalankan di memori.
///
/// Mode aplikasi ditentukan environment variable "Hardened" (true / false).
/// </summary>
public class SecurityHeaderTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;

    public SecurityHeaderTests(WebApplicationFactory<Program> factory)
    {
        _client = factory.CreateClient();
    }

    // ZAP: "Content Security Policy Header Not Set"
    [Fact]
    public async Task Beranda_memiliki_header_Content_Security_Policy()
    {
        var response = await _client.GetAsync("/");

        Assert.True(response.Headers.Contains("Content-Security-Policy"),
            "Header Content-Security-Policy belum dipasang.");
    }

    // ZAP: "Missing Anti-clickjacking Header"
    [Fact]
    public async Task Beranda_memiliki_header_anti_clickjacking()
    {
        var response = await _client.GetAsync("/");

        Assert.True(response.Headers.Contains("X-Frame-Options"),
            "Header X-Frame-Options belum dipasang.");
    }

    // ZAP: "X-Content-Type-Options Header Missing"
    [Fact]
    public async Task Beranda_memiliki_header_nosniff()
    {
        var response = await _client.GetAsync("/");

        Assert.True(response.Headers.TryGetValues("X-Content-Type-Options", out var values),
            "Header X-Content-Type-Options belum dipasang.");
        Assert.Contains("nosniff", values!);
    }

    // ZAP: "Cookie No HttpOnly Flag" dan "Cookie without SameSite Attribute"
    [Fact]
    public async Task Cookie_session_memiliki_atribut_keamanan()
    {
        var response = await _client.GetAsync("/");

        Assert.True(response.Headers.TryGetValues("Set-Cookie", out var cookies),
            "Server tidak mengirim cookie.");

        var cookie = string.Join(";", cookies!).ToLowerInvariant();
        Assert.Contains("httponly", cookie);
        Assert.Contains("samesite=strict", cookie);
    }
}
