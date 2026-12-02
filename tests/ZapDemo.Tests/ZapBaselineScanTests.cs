using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace ZapDemo.Tests;

/// <summary>Tes ZAP hanya jalan jika RUN_ZAP=1 (butuh Docker dan aplikasi yang sedang berjalan).</summary>
public sealed class ZapFactAttribute : FactAttribute
{
    public ZapFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("RUN_ZAP") != "1")
            Skip = "Dilewati. Jalankan aplikasi, lalu set RUN_ZAP=1 untuk memakai ZAP.";
    }
}

/// <summary>
/// Pengujian LENGKAP: menjalankan ZAP baseline scan (lewat Docker) ke aplikasi
/// yang sedang berjalan, membaca laporan JSON, lalu gagal jika ada temuan nyata
/// berisiko Low atau lebih tinggi. False positive yang sudah diverifikasi
/// (lihat ZapReport.KnownFalsePositives) tidak membuat tes gagal.
/// </summary>
public class ZapBaselineScanTests
{
    private readonly ITestOutputHelper _output;

    public ZapBaselineScanTests(ITestOutputHelper output) => _output = output;

    [ZapFact]
    public void Baseline_scan_tidak_menemukan_temuan_nyata_Low_atau_lebih()
    {
        // 1. Siapkan alamat target dan folder laporan.
        var target = Environment.GetEnvironmentVariable("ZAP_TARGET")
                     ?? "http://host.docker.internal:5080";

        var reportDir = Path.Combine(Path.GetTempPath(), "zap-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(reportDir);
        if (!OperatingSystem.IsWindows())
        {
            // Container ZAP perlu izin menulis di folder ini (Linux/macOS).
            File.SetUnixFileMode(reportDir, (UnixFileMode)0b111_111_111);
        }

        // 2. Jalankan ZAP baseline scan lewat Docker.
        var arguments =
            "run --rm --add-host=host.docker.internal:host-gateway " +
            $"-v \"{reportDir}:/zap/wrk/:rw\" " +
            "ghcr.io/zaproxy/zaproxy:stable " +
            $"zap-baseline.py -t {target} -J report.json -m 1 -I";

        var startInfo = new ProcessStartInfo("docker", arguments)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        using var process = Process.Start(startInfo)
                            ?? throw new InvalidOperationException("Docker tidak dapat dijalankan.");
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();

        if (!process.WaitForExit(TimeSpan.FromMinutes(5)))
        {
            process.Kill(entireProcessTree: true);
            Assert.Fail("ZAP melebihi batas waktu 5 menit.");
        }

        stdout.Wait();
        stderr.Wait();

        // 3. Baca laporan.
        var reportPath = Path.Combine(reportDir, "report.json");
        Assert.True(File.Exists(reportPath),
            "Laporan ZAP tidak dibuat. Pastikan Docker aktif dan aplikasi berjalan.\n" + stderr.Result);

        var alerts = ZapReport.Parse(File.ReadAllText(reportPath));

        _output.WriteLine($"Target: {target}");
        _output.WriteLine($"Jumlah temuan: {alerts.Count}");
        foreach (var alert in alerts.OrderByDescending(a => a.RiskCode))
        {
            var label = ZapReport.IsFalsePositive(alert) ? " (FALSE POSITIVE, sudah ditriase)" : "";
            _output.WriteLine($"- [{alert.RiskDescription}] {alert.Name}{label}");
            foreach (var i in alert.Instances.Take(3))
                _output.WriteLine($"    {i.Path}  {i.Evidence}");
        }

        // 4. Analisis: temuan Low (1) ke atas yang BUKAN false positive dianggap nyata.
        var real = alerts.Where(a => a.RiskCode >= 1 && !ZapReport.IsFalsePositive(a)).ToList();

        Assert.True(real.Count == 0,
            "Temuan nyata (Low ke atas): " + string.Join("; ", real.Select(a => $"{a.Name} [{a.RiskDescription}]")));
    }
}
