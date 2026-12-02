using System.Text.Json;
using System.Text.RegularExpressions;

namespace ZapDemo.Tests;

/// <summary>Satu lokasi (URL) tempat sebuah temuan muncul.</summary>
public record ZapInstance(string Path, string Evidence);

/// <summary>Satu temuan (alert) dari laporan JSON ZAP.</summary>
public record ZapAlert(
    string PluginId, string Name, int RiskCode, string RiskDescription,
    List<ZapInstance> Instances);

/// <summary>Catatan false positive: temuan yang sudah diperiksa manual dan bukan celah.</summary>
public record FalsePositive(string PluginId, string PathPattern, string EvidencePattern, string Reason);

public static class ZapReport
{
    /// <summary>
    /// Daftar false positive yang sudah diverifikasi kelompok.
    /// Dicocokkan per aturan, URL, DAN evidence, bukan mematikan satu aturan penuh,
    /// agar temuan nyata dari aturan yang sama di halaman lain tetap terdeteksi.
    /// </summary>
    public static readonly List<FalsePositive> KnownFalsePositives =
    [
        new("10096", "^/katalog$", @"^1798000\d{3}$",
            "Angka itu kode inventaris buku di halaman /katalog, bukan timestamp.")
    ];

    /// <summary>
    /// Membaca laporan JSON ZAP.
    /// RiskCode: 0 = Informational, 1 = Low, 2 = Medium, 3 = High.
    /// </summary>
    public static List<ZapAlert> Parse(string json)
    {
        var alerts = new List<ZapAlert>();
        using var doc = JsonDocument.Parse(json);

        foreach (var site in doc.RootElement.GetProperty("site").EnumerateArray())
        {
            if (!site.TryGetProperty("alerts", out var siteAlerts)) continue;

            foreach (var alert in siteAlerts.EnumerateArray())
            {
                var instances = new List<ZapInstance>();
                if (alert.TryGetProperty("instances", out var list))
                {
                    foreach (var i in list.EnumerateArray())
                    {
                        var uri = i.TryGetProperty("uri", out var u) ? u.GetString() ?? "" : "";
                        var path = Uri.TryCreate(uri, UriKind.Absolute, out var parsed)
                            ? parsed.AbsolutePath : uri;
                        var evidence = i.TryGetProperty("evidence", out var e) ? e.GetString() ?? "" : "";
                        instances.Add(new ZapInstance(path, evidence));
                    }
                }

                alerts.Add(new ZapAlert(
                    alert.TryGetProperty("pluginid", out var id) ? id.GetString() ?? "" : "",
                    alert.GetProperty("name").GetString() ?? "(tanpa nama)",
                    int.Parse(alert.GetProperty("riskcode").GetString() ?? "0"),
                    alert.GetProperty("riskdesc").GetString() ?? "",
                    instances));
            }
        }

        return alerts;
    }

    /// <summary>
    /// True jika SEMUA lokasi temuan ini cocok dengan catatan false positive.
    /// Jika ada satu saja lokasi yang tidak cocok, temuan dianggap nyata.
    /// </summary>
    public static bool IsFalsePositive(ZapAlert alert) =>
        alert.Instances.Count > 0 &&
        alert.Instances.All(i => KnownFalsePositives.Any(fp =>
            fp.PluginId == alert.PluginId
            && Regex.IsMatch(i.Path, fp.PathPattern)
            && Regex.IsMatch(i.Evidence, fp.EvidencePattern)));
}
