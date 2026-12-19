# NOVA Island — Validasi perangkat (ASUS X409FJ)

Dokumen ini adalah **daftar uji manual**. Semua hasil fisik berstatus `NOT TESTED` sampai Anda menjalankannya langsung di ASUS X409FJ (Windows 11, Core i5 Gen 8, RAM 8 GB, NVIDIA MX230). CI (runner Windows virtual, satu monitor, 100%, tanpa audio nyata, tanpa GPU) **tidak** menggantikan pengujian ini.

## 1. Mendapatkan dan menjalankan aplikasi

1. Buka tab **Actions** di GitHub → run `build` untuk commit yang diuji → bagian **Artifacts** → unduh `NovaIsland-win-x64` (berisi `NovaIsland-win-x64-<commit>.zip`). Perlu login GitHub; artifact disimpan 30 hari.
2. Ekstrak zip ke folder biasa (mis. `C:\NovaIsland`). Jangan jalankan dari dalam zip.
3. Jalankan `NovaIsland.exe`. Aplikasi *self-contained* (win-x64): **tidak perlu** memasang .NET. Jika SmartScreen memperingatkan (aplikasi belum ditandatangani), pilih *More info → Run anyway*.
4. Tidak ada ikon tray. Buka panel dengan klik pill atau **Ctrl+Alt+N**; **Esc** menutup. Keluar lewat tombol keluar di panel (atau Task Manager). Menjalankan lagi saat sudah berjalan hanya membuka panel salinan pertama.
5. Log: `%LOCALAPPDATA%\NovaIsland\logs\nova.log`. Pengaturan: `%LOCALAPPDATA%\NovaIsland\settings.json`. Hapus file ini untuk mengembalikan semuanya ke default.

Bangun sendiri (opsional): .NET 10 SDK (`global.json`: 10.0.100, rollForward latestFeature), Windows 10 19041+ / Windows 11 x64.
`dotnet publish src/NovaIsland.App/NovaIsland.App.csproj -c Release -r win-x64 --self-contained true -o publish`

Dependensi runtime: WPF, WinRT `Windows.Media.Control` (SMTC) dan Core Audio (`IAudioMeterInformation`) — semuanya bawaan Windows 10/11, tanpa paket NuGet pihak ketiga.

## 2. Persiapan

- Catat: versi Windows, skala layar awal, jumlah monitor.
- Siapkan file `.lrc` untuk satu lagu, mis. `Artis - Judul.lrc` (nama sesuai "Artis - Judul" atau "Judul"), berisi baris `[mm:ss.xx] teks`. Pilih lewat Setelan → Musik → *Pilih folder…* (atau *Muat file LRC* di halaman Lirik). Tidak ada pencarian lirik online.
- Siapkan Task Manager (tab Details, kolom *Working set* dan CPU) untuk `NovaIsland.exe`.
- Simpan bukti (screenshot/foto/catatan angka) dan tulis nama berkas di kolom *Bukti*.

## 3. Langkah uji

Isi status hanya `PASS`, `FAIL`, atau `NOT TESTED`.

### A. Spotify dan Windows SMTC
1. Putar lagu di Spotify desktop. Pill harus berubah menjadi pill musik dengan judul, artis, artwork. Buka tab Musik: judul/artis/aplikasi/artwork/progress benar.
2. Ganti lagu di Spotify: metadata dan artwork berganti tanpa layout melompat.
3. Pause dari Spotify → pill menampilkan ikon putar. Tutup Spotify → pill musik hilang.
4. Ulangi dengan pemutar lain (YouTube di browser, pemutar bawaan Windows) bila ada.

### B. Kontrol Play/Pause/Next/Previous
1. Klik Play/Pause pada pill: Spotify benar-benar berhenti/jalan.
2. Pada tab Musik dan kartu Beranda: Previous, Play/Pause, Next bekerja di Spotify.
3. Geser progress (seek) bila pemutar mendukung.

### C. Lirik LRC dan tiga posisi
1. Muat `.lrc` untuk lagu yang diputar. Garis aktif mengikuti waktu lagu.
2. Setelan → Musik → posisi **Di dalam pill**, **Di bawah pill**, **Panel terbuka**: lirik muncul di tempat yang benar, teks panjang terpotong rapi, tidak menutupi tombol.
3. Ganti lagu: lirik reset (tidak ada sisa baris lagu sebelumnya). Seek: lirik menyusul.
4. Matikan lirik: musik tetap terdeteksi. File rusak/kosong: pesan "Lyrics unavailable", tidak crash.

### C2. Lirik online dan hover (Tahap 1F)
1. Setelan → Musik: "Cari lirik online" menyala. Putar lagu populer tanpa file LRC: status "Mencari…" lalu lirik tersinkron muncul. Matikan opsi: lirik online berhenti dicari; tutup Wi-Fi: pesan "Lirik belum bisa diambil", nyalakan Wi-Fi: dicoba lagi otomatis.
2. Hover: diamkan kursor di pill ±0,2 dtk → panel terbuka; geser kursor ke panel → tetap terbuka; pergi → menutup setelah jeda. Lewati pill cepat → tidak terbuka. Coba juga dengan touchpad. Matikan "Buka saat kursor masuk" / "Tutup otomatis" di Setelan → Umum.
3. Idle: pill hanya tanda N; opsi "Dengan jam" menambah jam.

### D. Visualizer dengan audio nyata
1. Putar musik keras dengan keluaran default (speaker/headphone). Empat batang di pill bergerak mengikuti level.
2. Jeda: batang diam dan meredup. Matikan di Setelan → Musik: batang hilang.
3. Catatan: ini level keluaran *seluruh perangkat default*, bukan per aplikasi — suara dari aplikasi lain juga menggerakkannya. Itu perilaku yang dimaksud, bukan bug.
4. Periksa CPU saat visualizer aktif (lihat bagian I).

### E. DPI 100%, 125%, 150%
Setelan Windows → Sistem → Layar → Skala. Untuk tiap skala (sign-out mungkin diperlukan): pill menempel di tepi atas, tidak ada teks terpotong, panel tidak keluar layar, tab Setelan terbaca, slider Ukuran bekerja.

### F. Multi-monitor
Dengan monitor kedua (skala berbeda bila ada): pilih monitor di Setelan → Posisi; pindahkan jendela aplikasi lain; cabut/pasang monitor saat aplikasi berjalan: pill tetap di layar yang valid.

### G. Sleep/resume
Sleep laptop ±1 menit, bangunkan: pill tampil di posisi benar, musik terdeteksi ulang, tidak ada error di log.

### H. Always-on-top dan posisi bezel
Pill di tepi atas (posisi Integrated), di atas jendela biasa, tidak muncul di Alt+Tab, tidak mengambil fokus saat diklik. Video layar penuh/game: island bersembunyi lalu kembali. Posisi Tengah/Kiri/Kanan dan offset vertikal/horizontal bekerja.

### I. Stabilitas, RAM, CPU
Catat dari Task Manager: (1) pill idle 2 menit, (2) pill musik + visualizer 2 menit, (3) panel terbuka, (4) live blur menyala. Biarkan berjalan 30 menit sambil memutar musik: tidak ada lonjakan RAM berkelanjutan, tidak ada crash/hang, log bersih. Referensi CI (bukan perangkat nyata): idle ≈ 0% CPU, RAM ≈ 140–170 MB.

### J. Kualitas visual (subjektif)
Kaca terbaca, tidak berkedip, animasi halus saat buka/tutup dan ganti lagu, tidak ada teks bertumpuk/terpotong.

## 4. Tabel hasil

Semua baris tetap `NOT TESTED` sampai diuji di ASUS X409FJ.

| ID | Pengujian | Status | Bukti | Catatan |
|---|---|---|---|---|
| A1 | Spotify terdeteksi (judul/artis/artwork) | NOT TESTED | | |
| A2 | Ganti lagu memperbarui metadata/artwork | NOT TESTED | | |
| A3 | Pause / tutup Spotify ditangani | NOT TESTED | | |
| A4 | Pemutar lain (browser/Windows) | NOT TESTED | | |
| B1 | Play/Pause pada pill mengendalikan Spotify | NOT TESTED | | |
| B2 | Previous/Next (tab Musik & Beranda) | NOT TESTED | | |
| B3 | Seek | NOT TESTED | | |
| C1 | LRC tersinkron dengan lagu | NOT TESTED | | |
| C2 | Posisi lirik: Di dalam pill | NOT TESTED | | |
| C3 | Posisi lirik: Di bawah pill | NOT TESTED | | |
| C4 | Posisi lirik: Panel terbuka | NOT TESTED | | |
| C5 | Reset lirik saat ganti lagu / seek | NOT TESTED | | |
| C6 | Sembunyikan lirik; file rusak/kosong | NOT TESTED | | |
| C7 | Lirik online (LRCLIB) untuk lagu populer; offline/retry | NOT TESTED | | |
| C8 | Hover buka / auto-collapse / opsi dimatikan | NOT TESTED | | |
| C9 | Idle minimal dan opsi jam | NOT TESTED | | |
| C10 | Lirik minimal: pill hanya berisi baris lirik, mengikuti lagu, jeda menahan baris + penanda "II", berhenti kembali ke idle | NOT TESTED | | |
| C11 | Lirik minimal: indikator mencari, status "Lirik tidak tersedia", opsi perilaku (Status/Judul/Tanda), posisi teks, durasi transisi | NOT TESTED | | |
| C12 | Profil kaca Subtle / Balanced / Premium + slider Opasitas & Intensitas di wallpaper terang dan gelap | NOT TESTED | | |
| K1 | Performance: CPU total, CPU NOVA, nama prosesor, 8 prosesor logis cocok dengan Task Manager | NOT TESTED | | |
| K2 | Performance: RAM total/terpakai/tersedia cocok dengan Task Manager; RAM NOVA Island | NOT TESTED | | |
| K3 | Performance: GPU — **Intel UHD dan NVIDIA MX230 keduanya muncul** (dua adaptor), utilisasi per adaptor, memori dedicated/shared | NOT TESTED | | |
| K4 | Performance: suhu GPU tampil N/A (tidak ada API Windows tanpa driver vendor) | NOT TESTED | | |
| K5 | Performance: disk baca/tulis dan jaringan unduh/unggah; sampel berhenti saat halaman ditutup (CPU kembali ke idle) | NOT TESTED | | |
| D1 | Visualizer bergerak dengan audio nyata | NOT TESTED | | |
| D2 | Visualizer diam saat jeda; dapat dimatikan | NOT TESTED | | |
| E1 | DPI 100% | NOT TESTED | | |
| E2 | DPI 125% | NOT TESTED | | |
| E3 | DPI 150% | NOT TESTED | | |
| F1 | Monitor kedua / skala berbeda | NOT TESTED | | |
| F2 | Cabut/pasang monitor | NOT TESTED | | |
| G1 | Sleep/resume | NOT TESTED | | |
| H1 | Always-on-top, tanpa fokus, posisi bezel | NOT TESTED | | |
| H2 | Layar penuh: sembunyi/kembali | NOT TESTED | | |
| I1 | CPU idle / musik / panel terbuka | NOT TESTED | | |
| I2 | RAM dan stabilitas 30 menit | NOT TESTED | | |
| J1 | Kualitas visual kaca & animasi | NOT TESTED | | |

## 5. Melaporkan hasil

Kirim tabel yang sudah diisi, screenshot, dan bagian relevan dari `nova.log`. Untuk setiap FAIL: langkah, hasil yang terlihat, hasil yang diharapkan, skala layar dan jumlah monitor.
