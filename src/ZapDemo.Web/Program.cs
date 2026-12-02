// Aplikasi web kecil untuk latihan security testing dengan OWASP ZAP.
//
//   Hardened = false  -> versi RENTAN  (sengaja tidak aman, akan ditemukan ZAP)
//   Hardened = true   -> versi AMAN    (setelah perbaikan / remediation)
//
// Cara mengganti mode: lihat README.md bagian "Cara menjalankan".

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

var hardened = app.Configuration.GetValue<bool>("Hardened");

// ---------------------------------------------------------------
// PERBAIKAN 1: header keamanan.
// Hanya dipasang pada mode aman.
// ---------------------------------------------------------------
if (hardened)
{
    app.Use(async (context, next) =>
    {
        var headers = context.Response.Headers;

        // Menjawab temuan "Content Security Policy Header Not Set"
        headers["Content-Security-Policy"] = "default-src 'self'; frame-ancestors 'none'; form-action 'self'";

        // Menjawab temuan "Missing Anti-clickjacking Header"
        headers["X-Frame-Options"] = "DENY";

        // Menjawab temuan "X-Content-Type-Options Header Missing"
        headers["X-Content-Type-Options"] = "nosniff";

        // Header tambahan yang juga disarankan ZAP
        headers["Referrer-Policy"] = "no-referrer";
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
        headers["Cross-Origin-Opener-Policy"] = "same-origin";
        headers["Cross-Origin-Resource-Policy"] = "same-origin";

        await next();
    });
}

// ---------------------------------------------------------------
// Halaman beranda: sekaligus membuat cookie "session".
// ---------------------------------------------------------------
app.MapGet("/", (HttpContext context) =>
{
    // PERBAIKAN 2: atribut cookie.
    // Mode rentan  : cookie polos (tanpa HttpOnly, Secure, SameSite)
    // Mode aman    : cookie dibatasi
    var cookieOptions = hardened
        ? new CookieOptions { HttpOnly = true, Secure = true, SameSite = SameSiteMode.Strict }
        : new CookieOptions();

    context.Response.Cookies.Append("session", Guid.NewGuid().ToString("N"), cookieOptions);

    return Results.Content(Page("Beranda", hardened,
        "Halo! Ini aplikasi latihan untuk diuji dengan OWASP ZAP."), "text/html");
});

app.MapGet("/about", () =>
    Results.Content(Page("Tentang", hardened,
        "Halaman kedua, supaya spider ZAP punya lebih dari satu halaman untuk dijelajahi."), "text/html"));

// ---------------------------------------------------------------
// Halaman katalog: sengaja dibuat untuk latihan FALSE POSITIVE.
// "Kode inventaris" hanyalah nomor urut buku. Namun bentuknya 10 digit
// dan mirip Unix timestamp, sehingga ZAP (aturan 10096, "Timestamp
// Disclosure - Unix") melaporkannya padahal bukan celah keamanan.
// ---------------------------------------------------------------
app.MapGet("/katalog", () =>
    Results.Content(Page("Katalog", hardened, """
        <table border="1" cellpadding="6">
          <tr><th>Judul</th><th>Kode inventaris</th></tr>
          <tr><td>Pengujian Perangkat Lunak</td><td>1798000123</td></tr>
          <tr><td>Dasar Keamanan Web</td><td>1798000789</td></tr>
        </table>
        """), "text/html"));

app.Run();

static string Page(string title, bool hardened, string body)
{
    var mode = hardened ? "AMAN (Hardened)" : "RENTAN (Vulnerable)";
    return $"""
        <!DOCTYPE html>
        <html lang="id">
        <head>
          <meta charset="utf-8">
          <title>{title} - ZapDemo</title>
        </head>
        <body>
          <h1>{title}</h1>
          <p>{body}</p>
          <p><strong>Mode:</strong> {mode}</p>
          <p><a href="/">Beranda</a> | <a href="/about">Tentang</a> | <a href="/katalog">Katalog</a></p>
        </body>
        </html>
        """;
}

// Diperlukan agar proyek pengujian bisa menjalankan aplikasi ini di memori.
public partial class Program { }
