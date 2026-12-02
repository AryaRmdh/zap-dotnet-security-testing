using Xunit;

namespace ZapDemo.Tests;

/// <summary>
/// Tes CEPAT tanpa Docker: memastikan logika triase false positive benar,
/// memakai potongan laporan JSON ZAP buatan sendiri.
/// </summary>
public class ZapReportTests
{
    private static string Report(string path, string evidence) => $$"""
        { "site": [ { "alerts": [ {
            "pluginid": "10096", "name": "Timestamp Disclosure - Unix",
            "riskcode": "1", "riskdesc": "Low (Low)",
            "instances": [ { "uri": "http://localhost:5080{{path}}", "evidence": "{{evidence}}" } ]
        } ] } ] }
        """;

    [Fact]
    public void Nomor_inventaris_di_katalog_adalah_false_positive()
    {
        var alert = ZapReport.Parse(Report("/katalog", "1798000123")).Single();

        Assert.True(ZapReport.IsFalsePositive(alert));
    }

    [Fact]
    public void Aturan_yang_sama_di_halaman_lain_tetap_dianggap_temuan_nyata()
    {
        // Evidence sama, tetapi di halaman /about: tidak ada catatan triase untuknya.
        var alert = ZapReport.Parse(Report("/about", "1798000123")).Single();

        Assert.False(ZapReport.IsFalsePositive(alert));
    }
}
