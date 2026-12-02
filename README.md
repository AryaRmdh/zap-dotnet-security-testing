# Security Testing dengan OWASP ZAP di C# / .NET

Tutorial singkat: menguji keamanan sebuah aplikasi web ASP.NET Core memakai **OWASP ZAP**,
membaca hasilnya, memperbaiki celahnya, lalu memastikan perbaikannya berhasil lewat **scan ulang**.

Tugas mata kuliah: Non-Functional / Quality Attribute Testing (atribut kualitas: **Security**).

**Fokus:** baseline scan, security findings, false positives, remediation, rescanning.

| Anggota | NRP |
|---|---|
| Ziyad Raziq L. A. | 5053241042 |
| Arya Ramadhan | 5053241033 |
| Farrel Ahmad L | 5053241035 |
| Rafian Dany | 5053241008 |

---

## 1. Pengenalan Singkat

**ZAP (Zed Attack Proxy)** adalah alat gratis dan open source untuk menguji keamanan aplikasi web.
ZAP bekerja seperti penguji yang berpura-pura menjadi penyerang: mencari celah lebih dulu,
sebelum penyerang sungguhan menemukannya.

Di tutorial ini kita memakai **baseline scan**, yaitu pemindaian pasif yang cepat dan aman
(ZAP hanya mengamati, tidak menyerang).

Alur yang kita latih:

```
Scan awal  ->  Baca temuan  ->  Perbaiki  ->  Scan ulang
(app rentan)    (ZAP + tes C#)   (Hardened)    (app aman, tes lulus)
```

Isi repository:

| Bagian | Fungsi |
|---|---|
| `src/ZapDemo.Web` | Aplikasi ASP.NET Core kecil dengan dua mode: **rentan** dan **aman** |
| `tests/ZapDemo.Tests` | Pengujian C# (xUnit): tes header dan tes triase (cepat, tanpa Docker), serta tes ZAP lewat Docker (lengkap) |

Struktur folder:

```
zap-dotnet-security-testing/
├── README.md
├── src/ZapDemo.Web/
│   ├── Program.cs              <- aplikasi + perbaikan keamanan
│   ├── appsettings.json        <- pengaturan mode (Hardened)
│   └── ZapDemo.Web.csproj
└── tests/ZapDemo.Tests/
    ├── SecurityHeaderTests.cs  <- tes cepat tanpa Docker
    ├── ZapBaselineScanTests.cs <- tes ZAP (butuh Docker)
    ├── ZapReportTests.cs       <- tes logika false positive (tanpa Docker)
    ├── ZapReport.cs            <- pembaca laporan JSON ZAP + daftar false positive
    └── ZapDemo.Tests.csproj
```

---

## 2. Persiapan Lingkungan

| Kebutuhan | Keterangan | Cek dengan |
|---|---|---|
| .NET SDK 10 | Kalau memakai .NET 8/9, ubah `TargetFramework` di kedua `.csproj` | `dotnet --version` |
| Git | Untuk clone repository | `git --version` |
| Docker | Untuk menjalankan ZAP (Docker Desktop di Windows/macOS) | `docker --version` |

Docker hanya dibutuhkan untuk bagian ZAP. Tes header (Bagian 5A) bisa jalan tanpa Docker.

> **Penting:** hanya pindai aplikasi milik sendiri atau yang sudah memberi izin.
> Memindai sistem orang lain tanpa izin dapat melanggar hukum.

---

## 3. Instalasi

```bash
git clone <url-repository-ini>
cd zap-dotnet-security-testing

dotnet restore tests/ZapDemo.Tests
dotnet build tests/ZapDemo.Tests
```

(Perintah `dotnet build` pada proyek tes ikut membangun aplikasi webnya.)

Download image ZAP sekali saja agar scan nanti lebih cepat:

```bash
docker pull ghcr.io/zaproxy/zaproxy:stable
```

---

## 4. Langkah Implementasi Pengujian

### 4.1 Aplikasi yang diuji (`src/ZapDemo.Web/Program.cs`)

Aplikasi punya tiga halaman (`/`, `/about`, dan `/katalog`) dan satu cookie `session`. Perilakunya diatur oleh
pengaturan `Hardened`:

| Mode | `Hardened` | Isi |
|---|---|---|
| Rentan | `false` (bawaan) | Tanpa header keamanan, cookie polos |
| Aman | `true` | Header keamanan dipasang, cookie dibatasi |

Perbaikannya ada di dalam `if (hardened)` dan di `CookieOptions` pada `Program.cs`.

### 4.2 Temuan yang diuji, dan perbaikannya

| Temuan di ZAP | Tes C# | Perbaikan di `Program.cs` |
|---|---|---|
| Content Security Policy Header Not Set | `Beranda_memiliki_header_Content_Security_Policy` | Header `Content-Security-Policy` |
| Missing Anti-clickjacking Header | `Beranda_memiliki_header_anti_clickjacking` | Header `X-Frame-Options: DENY` |
| X-Content-Type-Options Header Missing | `Beranda_memiliki_header_nosniff` | Header `X-Content-Type-Options: nosniff` |
| Cookie No HttpOnly Flag / without SameSite Attribute | `Cookie_session_memiliki_atribut_keamanan` | `HttpOnly = true`, `SameSite = Strict` |
| Timestamp Disclosure - Unix (**false positive**) | `ZapReportTests` | Tidak diperbaiki: dicatat di `ZapReport.KnownFalsePositives` |

### 4.3 Dua jenis pengujian (`tests/ZapDemo.Tests`)

**A. Tes cepat (`SecurityHeaderTests.cs` dan `ZapReportTests.cs`)** — tanpa Docker.
Aplikasi dijalankan di memori, lalu tes memeriksa header dan cookie pada halaman beranda.
Contoh isinya:

```csharp
[Fact]
public async Task Beranda_memiliki_header_nosniff()
{
    var response = await _client.GetAsync("/");

    Assert.True(response.Headers.TryGetValues("X-Content-Type-Options", out var values));
    Assert.Contains("nosniff", values!);
}
```

**B. Tes ZAP (`ZapBaselineScanTests.cs`)** — lengkap, butuh Docker.
Tes ini melakukan empat hal, sama seperti langkah demo manual:

1. Menjalankan `zap-baseline.py` lewat Docker ke aplikasi yang sedang berjalan.
2. ZAP menyimpan laporan `report.json`.
3. `ZapReport.cs` membaca laporan menjadi daftar temuan (nama dan tingkat risiko).
4. Tes **gagal** jika ada temuan **nyata** berisiko **Low atau lebih tinggi**. Temuan yang sudah diverifikasi sebagai false positive tidak dihitung (lihat Bagian 6B).

Tes ZAP dilewati otomatis kecuali `RUN_ZAP=1`, supaya `dotnet test` biasa tetap cepat.

---

## 5. Cara Menjalankan

Semua perintah dijalankan dari folder utama repository.
Contoh di bawah memakai Bash (Linux/macOS/Git Bash). Untuk PowerShell, ganti
`NAMA=nilai perintah` dengan `$env:NAMA="nilai"` di baris sendiri, lalu jalankan perintahnya.

### Langkah 1 — Uji versi RENTAN (hasil diharapkan: gagal)

**5A. Tes header (tanpa Docker):**

```bash
dotnet test tests/ZapDemo.Tests
```

**5B. Tes ZAP (dengan Docker).** Buka dua terminal.

Terminal 1, jalankan aplikasi:

```bash
dotnet run --project src/ZapDemo.Web
```

Terminal 2, jalankan tes ZAP:

```bash
RUN_ZAP=1 dotnet test tests/ZapDemo.Tests --filter ZapBaseline --logger "console;verbosity=detailed"
```

(PowerShell: `$env:RUN_ZAP="1"` lalu `dotnet test ...`.)

### Langkah 2 — Baca hasilnya

Lihat daftar temuan yang dicetak tes. Untuk laporan HTML yang enak dilihat saat presentasi,
jalankan ZAP manual (aplikasi tetap berjalan di Terminal 1):

```bash
mkdir -p zap-report && chmod 777 zap-report

docker run --rm --add-host=host.docker.internal:host-gateway \
  -v "$(pwd)/zap-report:/zap/wrk/:rw" \
  -t ghcr.io/zaproxy/zaproxy:stable \
  zap-baseline.py -t http://host.docker.internal:5080 -r laporan.html -I
```

Buka `zap-report/laporan.html` di browser. Perhatikan tingkat risiko, URL terdampak, dan saran perbaikannya.

Penjelasan opsi: `-t` alamat target, `-r` nama file laporan HTML, `-I` jangan gagal hanya karena ada peringatan.
`host.docker.internal` adalah cara container Docker menjangkau aplikasi di komputer kita.

### Langkah 3 — Perbaiki, lalu scan ulang

Hentikan aplikasi (Ctrl+C), lalu jalankan versi aman:

```bash
Hardened=true dotnet run --project src/ZapDemo.Web
```

Ulangi pengujian:

```bash
# Terminal 2
Hardened=true dotnet test tests/ZapDemo.Tests
RUN_ZAP=1 dotnet test tests/ZapDemo.Tests --filter ZapBaseline --logger "console;verbosity=detailed"
```

> Variabel `Hardened=true` harus diberikan di perintah `dotnet test` juga, karena tes header
> menjalankan aplikasinya sendiri di memori. Tes ZAP menguji aplikasi yang berjalan di Terminal 1.

---

## 6. Hasil yang Diharapkan

| Skenario | Tes header (`dotnet test`) | Tes ZAP |
|---|---|---|
| Versi rentan (`Hardened=false`) | 4 tes header **gagal**, 2 tes triase lulus | **Gagal**: 5 jenis temuan nyata (CSP, anti-clickjacking, nosniff, cookie HttpOnly, cookie SameSite) |
| Versi aman (`Hardened=true`) | 6 tes **lulus** | **Lulus**: hanya tersisa false positive dan temuan informational |

Contoh keluaran tes header pada versi aman:

```
Passed!  - Failed: 0, Passed: 6, Skipped: 1
```

Catatan:
- Hasil baseline scan yang dicoba langsung (ZAP 2.17.0): versi rentan **7 peringatan**, versi aman **2 peringatan**
  (*Timestamp Disclosure - Unix* yang merupakan false positive, dan *Session Management Response Identified* yang hanya informational).
  Daftar temuan bisa sedikit berbeda antar versi ZAP.
- Angka jumlah tes di tabel adalah hasil rancangan tes. Cocokkan dengan keluaran `dotnet test` di komputer Anda.
- Setelah scan ulang, temuan lama harus hilang dan tidak ada temuan baru yang berisiko tinggi.
  Inilah inti dari *remediation* dan *rescanning*.

### 6B. Menangani false positive

Setelah perbaikan, ZAP masih melaporkan **Timestamp Disclosure - Unix** pada `/katalog` dengan evidence `1798000123`.

1. **Baca evidence:** angka 10 digit di halaman katalog.
2. **Verifikasi manual:** di `Program.cs` angka itu adalah *kode inventaris* buku, bukan waktu. Bukan celah, jadi **false positive**.
3. **Catat, jangan matikan aturannya.** `ZapReport.KnownFalsePositives` mencocokkan aturan, URL, dan evidence sekaligus, sehingga temuan nyata dari aturan yang sama di halaman lain tetap terdeteksi. Tes `ZapReportTests` membuktikan hal itu.

> Aturan ini hanya mengenali angka dalam rentang waktu di sekitar tanggal sekarang. Jika tutorial dijalankan jauh setelah 2026, temuan ini bisa tidak muncul. Ganti angka di `/katalog` dengan angka yang dekat dengan Unix time saat ini, dan sesuaikan pola evidence di `ZapReport.cs`.

---

## 7. Masalah Umum

| Masalah | Solusi |
|---|---|
| `Laporan ZAP tidak dibuat` | Pastikan Docker aktif dan aplikasi sedang berjalan di port 5080 |
| ZAP tidak bisa menjangkau aplikasi | Di Linux pastikan memakai `--add-host=host.docker.internal:host-gateway` (sudah ada di perintah di atas) |
| Aplikasi terbuka di jaringan (`0.0.0.0`) | Agar Docker bisa menjangkaunya. Gunakan hanya di jaringan tepercaya dan hentikan setelah selesai |
| Port 5080 sudah dipakai | Ubah `Urls` di `appsettings.json` dan `ZAP_TARGET` |
| Tes ZAP berstatus *Skipped* | Set `RUN_ZAP=1` |
| Temuan sama tetap muncul setelah perbaikan | Pastikan aplikasi dijalankan ulang dengan `Hardened=true` |

---

## 8. Referensi

- OWASP ZAP: https://www.zaproxy.org
- ZAP Baseline Scan: https://www.zaproxy.org/docs/docker/baseline-scan/
- ISO/IEC 25010 (atribut kualitas software, termasuk Security)
