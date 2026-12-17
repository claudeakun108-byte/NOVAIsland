# Lirik di NOVA Island

Urutan sumber saat lagu terdeteksi (Windows media session):

1. **File LRC lokal** — file yang Anda pilih untuk lagu itu, atau folder LRC (`Artis - Judul.lrc` / `Judul.lrc`). Selalu didahulukan.
2. **LRCLIB** (https://lrclib.net) — bila "Cari lirik online" menyala (default: menyala; Setelan → Musik).
3. Tidak ada hasil → status jelas ("Lyrics unavailable" / "Lirik belum bisa diambil") dengan tombol *Muat file LRC* dan *Cari lagi*.

## Status pencarian
Mencari · Ditemukan · Tidak ditemukan · Gagal (offline, timeout 8 dtk, batas permintaan, jawaban rusak). Hanya "Ditemukan" dan "Tidak ditemukan" diingat selama sesi; "Gagal" tidak diingat dan dicoba lagi saat lagu mulai, saat tombol *Cari lagi* ditekan, atau saat jaringan kembali.

## LRCLIB: yang diperiksa dan batasannya
- API publik, **tanpa API key**, gratis. Pencarian memakai `GET /api/get` (judul, artis, album, durasi) dengan cadangan `GET /api/search`.
- **Diuji nyata:** pada CI (runner GitHub Windows) langkah "Live LRCLIB endpoint check" memanggil lrclib.net sungguhan: lagu terkenal → lirik tersinkron ditemukan; lagu acak → tidak ditemukan, tanpa error. Itu bukti endpoint dan format jawabannya berfungsi pada saat uji, bukan jaminan ketersediaan.
- **Lisensi:** halaman dokumentasi LRCLIB yang saya baca tidak mencantumkan lisensi atau ketentuan penggunaan untuk *isi lirik*; lirik dikontribusikan pengguna komunitas dan LRCLIB tidak menyatakan memegang izin hak cipta untuk lirik tersebut. Karena itu: lirik hanya **ditampilkan** kepada pemutar lagunya, disimpan **hanya di memori** selama sesi (tidak ditulis ke disk, tidak dibundel, tidak didistribusikan ulang), dan fitur ini bisa dimatikan. Jika Anda butuh kepastian hukum, tanyakan langsung kepada pengelola LRCLIB atau pakai file LRC milik sendiri.
- **Privasi:** judul, artis, album, dan durasi lagu dikirim ke lrclib.net, dengan header `User-Agent: NovaIsland/0.1`. Tidak ada data lain yang dikirim. Matikan "Cari lirik online" untuk tidak mengirim apa pun.
- Penanganan batas permintaan: jawaban 429/503 menghentikan permintaan baru selama `Retry-After` (maks. 5 menit).
- Tidak ada scraping situs lirik. Tidak ada API key di kode.

## Menambah provider
Implementasikan `ILyricsProvider` (`FindAsync` → `LyricsResult?`) dan tambahkan ke daftar di `IslandWindow` (`new LyricsService([...])`).
