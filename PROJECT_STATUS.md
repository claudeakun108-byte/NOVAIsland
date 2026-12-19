# Project status

Last updated: 2026-12-14

## Current state

Last verified: 2026-12-17 (Stage 1E, CI only)

| Item | State |
|---|---|
| Stage 1–1D | PR #1 → #2 → #3 → #4 (stacked), all open, none merged; `main` untouched |
| Build on Windows (CI, .NET 10) | Passing |
| Unit tests | 71 of 71 passing |
| UI smoke test (CI, real SMTC fixture) | Passing |
| Runnable Windows build | CI artifact `NovaIsland-win-x64` (self-contained zip) |
| Manual check on the ASUS X409FJ | **Not done: every item in [DEVICE_VALIDATION.md](DEVICE_VALIDATION.md) is NOT TESTED** |
| Stage 2 | Not started; waits for device results or explicit approval |

## Roles

- **Primary developer:** all implementation, from Stage 1 onward.

If an earlier local Stage 1 exists outside this repository, compare it with this branch before pushing it. Do not add a second solution or project layout.

## Verified by CI (Windows runner, one monitor, 100% scaling)

- Always-on-top, hidden from Alt+Tab, takes no focus on mouse use
- Opening, navigating between pages, closing by button and by outside click
- Ctrl+Alt+N opens and Esc closes
- A second launch expands the running copy; quitting exits cleanly with no logged errors
- A changed setting is saved; live blur starts and can be switched off
- Idle CPU: under 1% of a core without live blur, under 5% with it

## Needs a manual check on the ASUS X409FJ

- [ ] Live blur: looks right, follows moving content, no flicker or lag
- [ ] CPU and memory with live blur, compact and open
- [ ] Morph animations, including rapid switching (CI has no hardware rendering to judge this)
- [ ] Hover, and clicks passing through the transparent area
- [ ] Tab and arrow keys inside panels
- [ ] Scaling at 125% and 150%
- [ ] Second monitor: move, unplug, different scaling
- [ ] Full-screen video or game: the island hides and returns
- [ ] Charger and network notices
- [ ] Resume from sleep
- [ ] Turning off "Transparency effects" gives the solid fallback

## Known limitations

- Music, lyrics and prayer pages are previews with sample data
- With live blur on, the island is missing from screenshots and screen sharing
- The chosen monitor is not remembered after a restart
- The island can cover title bar or tab text of a maximized window
- The faint shadow around the island also receives clicks
- No tray icon and no start with Windows

## Files being edited

| File or area | Owner | Branch |
|---|---|---|
| Stage 1 | Primary developer | `feature/stage-1` |

## Stage 1A.2 — Adaptive Liquid Glass (branch feature/stage-1)

Done and verified on CI (windows-latest): build 0 warnings/errors, 30/30 unit tests, smoke test incl. adaptive colour following a changed wallpaper (orange then green), preset/position/reduced-motion saved and kept after restart, reset, live backdrop on/off, previews render.

- Compact: thinner pill (idle shows only logo + time; Wi-Fi/battery only when relevant); music state with artwork, title and equalizer bars; prayer state (sample); hover and press scale.
- Expanded: shared header, close and 5-item navigation with sliding indicator; pages Beranda, Musik, Salat, Sistem, Setelan.
- Music: large artwork, colour taken from artwork for tint, glow, progress and play button; lyrics view with active line and click-to-seek. Content is still labelled sample data (real media: stage 1B).
- Theme engine (Core: Rgb, PaletteExtractor, ThemeBuilder; App: ThemeEngine, Wallpaper), motion profile with reduced motion.

Not verified on a real device: animation smoothness, hover feel, multi-monitor, 125/150% scaling, fullscreen hide, sleep/resume, live-backdrop appearance, Windows light theme (not supported yet; dark glass only).

## Stage 1A.3 — Poni-style minimalist glass + background customisation

Verified on CI: build 0 errors, 32/32 unit tests, smoke test (adaptive wallpaper, preset/accent/position saved, restart persistence, reset, custom image loaded, broken image falls back, live backdrop on/off, previews render).

- Lighter glass: the background picture stays visible; an automatic scrim keeps white text readable on bright pictures (unit-tested contrast >= 4.0 on every preset and brightness).
- Compact: idle pill = logo, time, chevron; music pill = artwork, title, artist, prev/play/next, equalizer.
- Expanded: header with NOVA, navigation (Beranda, Musik, Salat, Sistem, Setelan) and close; smaller panels.
- Background sources: Windows wallpaper, own image (JPG/PNG/WEBP if the codec exists; preview before Apply; unreadable file falls back to wallpaper), solid colour, presets Dark/Light/Aurora/Sunset/Ocean/Rose (drawn scenes), live window blur. Blur, glass transparency, overlay, accent (auto or colour) and reset in "Latar & Tema".
- Images decoded once at 480 px and cached (wallpaper, chosen image, scenes), re-read only when the file changes.

Not done / unverified: dark-text mode for light backgrounds (Light preset still uses white text with a stronger scrim), WEBP depends on the Windows codec, file picker not driven by the automated test (image set through settings file instead), real-device smoothness and DPI.

## Tahap 1A.4 — Bagian A: integrasi bezel atas (posisi dinamis)

- Posisi baru: **Menyatu** (default, menempel ke tepi atas layar, sudut atas rata), Tengah, Kiri, Kanan, Kustom (geser horizontal).
- "Jarak dari atas" 0–48 px (logis, ikut DPI) dan "Geser horizontal" (khusus Kustom) disimpan di pengaturan.
- Posisi dihitung dari area kerja monitor + DPI per monitor, dibatasi agar tidak keluar layar; dihitung ulang setelah tidur/bangun, perubahan resolusi/skala, dan pindah monitor.
- Diuji: unit test Core (36), smoke test CI (posisi tepi atas, offset vertikal, offset horizontal). Belum diuji di perangkat nyata: multi-monitor, skala 125/150%, tidur/bangun.
- Bagian B (deteksi musik otomatis + lirik) belum dikerjakan.

## Tahap 1A.4 — Bagian B: deteksi musik Windows + lirik dari file LRC lokal

**Perubahan framework:** `NovaIsland.App` kini menargetkan `net10.0-windows10.0.19041.0` (sebelumnya `net10.0-windows`). Alasan: proyeksi WinRT `Windows.Media.Control` (GlobalSystemMediaTransportControls) hanya tersedia dengan TFM versi Windows. 19041 = Windows 10 2004, jadi Windows 11 didukung. Dampak: folder output menjadi `bin/Release/net10.0-windows10.0.19041.0/` (workflow CI dan README diperbarui); `NovaIsland.Core` tetap `net10.0` tanpa dependensi UI. Tidak ada paket NuGet baru.

**Yang berfungsi (terverifikasi):**
- Deteksi sesi media Windows (SMTC): judul, artis, album, nama aplikasi, artwork, status, posisi; berubah saat lagu berganti; kembali idle saat berhenti/sesi ditutup. Berbasis event Windows + debounce 150 ms, tanpa polling. Sesi video/gambar tidak ditampilkan sebagai musik.
- Kontrol putar/jeda, berikutnya, sebelumnya, dan seek dikirim ke sesi Windows; tombol dinonaktifkan jika pemutar tidak mendukungnya.
- Lirik dari file `.lrc` lokal: pilih satu file per lagu, atau pilih folder (`Artis - Judul.lrc` / `Judul.lrc`). Parser LRC menangani banyak timestamp per baris, offset, urutan acak, tag, file kosong/rusak/tanpa timestamp.
- Lirik tampil otomatis sebagai perluasan pill ke bawah saat lagu diputar dan lirik tersinkron ada; menutup saat jeda/berhenti; tombol sembunyikan; opsi di tab Setelan → Musik.
- Tidak ada lirik → "Lyrics unavailable" + "Muat file LRC" / "Cari lagi"; hasil (termasuk "tidak ada") disimpan, tidak mencari berulang.

**Belum / bukan klaim:**
- Tidak ada provider lirik online (lisensi/ketentuan belum jelas). Arsitektur `ILyricsProvider` + `LyricsService` siap menambahkannya tanpa mengubah UI. Lirik otomatis dari internet TIDAK ada.
- Pengujian sesi media di CI memakai pemutar uji (`tests/MediaFixture`) yang mendaftarkan sesi SMTC nyata, bukan Spotify/YouTube Music/VLC. Perlu uji manual dengan pemutar sungguhan.
- Opsi "Lyrics Position" belum dibuat.

## Tahap 1C — Penyempurnaan visual terinspirasi Poni & pengalaman musik (branch feature/stage-1c-poni-visual-refinement)

Poni hanya referensi gaya; tidak ada kode/aset yang disalin.

**Ukuran (default baru, semuanya bisa diubah di Setelan → Ukuran):**
- Pill tertutup idle: 200×34 (sebelumnya 176×40). Lebar 140–320, tinggi 26–44.
- Pill musik: sekitar 290×40 (lebar = 1,45× lebar tertutup, 260–380; sebelumnya 400×56). Tombol Prev/Next dipindah ke panel; di pill hanya Play/Pause.
- Panel terbuka: tinggi dasar 252 (220–300); Musik/Lirik +36; Setelan 520. HostHeight 600.
- Konten pill menyesuaikan lebar: jam → visualizer → artis → artwork dibuang berurutan; judul selalu ada.

**Fitur yang benar-benar berfungsi (terverifikasi CI):** pengaturan tersimpan dan diterapkan (ukuran, kelengkungan, intensitas kaca, info pill tertutup, posisi lirik Di dalam pill / Di bawah pill / Panel terbuka), Restore Defaults, kartu musik di Beranda dengan kontrol, lirik tersembunyi tanpa mematikan deteksi musik.

**Visualizer:** meter level keluaran audio perangkat default (IAudioMeterInformation) — level seluruh perangkat, bukan per aplikasi, tidak ada perekaman. Di CI hanya terverifikasi tidak crash dan diam saat senyap; respons terhadap audio nyata BELUM diuji.

**Belum diverifikasi / perlu uji manual di ASUS X409FJ:** DPI 125%/150% (runner CI tidak bisa mengubah DPI, tidak ada screenshot 125%), multi-monitor, pemutar nyata (Spotify dsb.), perilaku visualizer dengan audio nyata, kesan visual kaca di layar fisik.

## Tahap 1D — Poles akhir, pembersihan XAML, kesiapan perangkat (branch feature/stage-1d-final-polish)

- Audit XAML (tes statis baru di Core.Tests): tidak ada x:Name/x:Key ganda dan tidak ada Style ganda di seluruh XAML. Duplicate Style di MusicView (MC3024, `PanelLyric` punya atribut `Style` sekaligus `TextBlock.Style`) sudah diperbaiki di Tahap 1C dengan menghapus atribut dan mempertahankan satu Style berbasis `Text.Body`; tes baru menjaga agar tidak muncul lagi.
- `HomeLyric` tetap bernama `HomeLyric` (satu-satunya deklarasi + dipakai smoke test). Baru: transisi fade saat baris berganti (Beranda dan halaman Musik), tidak ada animasi saat tersembunyi atau gerak dikurangi.
- Visualizer di pill meredup saat jeda. Sumbernya tetap level keluaran audio sistem (perangkat default), bukan per aplikasi.
- Lencana "LIRIK CONTOH" tidak lagi menempel ke tepi panel.
- Tetap perlu uji di ASUS X409FJ: DPI 125/150%, multi-monitor, sleep/resume, pemutar nyata, visualizer dengan audio nyata.

## Tahap 1E — Persiapan validasi perangkat (branch feature/stage-1e-device-validation)

- Job CI baru `package`: publish self-contained win-x64, cek aplikasi hasil publish tetap hidup 8 detik, zip, unggah sebagai artifact `NovaIsland-win-x64` (30 hari).
- `DEVICE_VALIDATION.md`: langkah uji manual dan tabel hasil. Semua pengujian fisik berstatus NOT TESTED — tidak ada hasil perangkat yang diklaim.
- Bagian "Current state" di atas diperbarui (sebelumnya usang: 23 tes, musik "belum dibuat").
- Bagian "Known limitations" lama di atas berasal dari Tahap 1A; yang masih berlaku: pilihan monitor tidak diingat setelah restart bila belum diubah, tidak ada tray/start with Windows. Musik/lirik kini nyata (lihat Tahap 1A.4 Part B), bukan pratinjau.

## Tahap 1F — Perilaku dinamis, lirik otomatis, kenyamanan visual (branch feature/stage-1f-dynamic-ux)

**Akar masalah (hasil audit):**
1. *Tidak dinamis / mengganggu saat idle:* island hanya bisa dibuka dengan klik; tidak ada hover maupun auto-collapse. Pill idle memuat logo + garis + jam + ikon panah dekoratif.
2. *Lirik tidak otomatis:* satu-satunya sumber adalah file LRC lokal; provider online memang sengaja tidak dibuat di Tahap 1B.
3. *Terasa aneh:* pill idle terlalu ramai; badan kaca mengikuti warna wallpaper dengan saturasi tinggi (pill hijau/oranye); kartu Salat di Beranda terpotong; border/highlight agak terang.

**Perubahan:**
- Hover membuka panel setelah jeda 120 ms (lewat sekilas tidak membuka); musik aktif → halaman Musik, selain itu Beranda. Auto-collapse setelah kursor pergi (default 1,2 dtk, 0,4–3 dtk) dan dibatalkan bila kursor kembali; tidak menutup saat tombol mouse ditekan, mode keyboard, dialog, atau halaman Setelan/Lirik. Panel yang dibuka keyboard tidak ditutup otomatis. Tidak ada timer jalan saat idle (timer satu-kali hanya saat ada yang tertunda). Opsi: Buka saat hover, Tutup otomatis, Jeda.
- Idle: default Minimal (hanya tanda N); opsi "Dengan jam". Ikon panah dekoratif dihapus.
- Lirik: `LrclibProvider` (+ `MetadataNormaliser`), urutan file lokal → LRCLIB, status Mencari/Ditemukan/Tidak ditemukan/Gagal, timeout 8 dtk, pembatalan, Retry-After, cache memori, coba lagi saat jaringan kembali. Detail, lisensi, privasi: [LYRICS.md](LYRICS.md).
- Visual: tint kaca dari wallpaper dikurangi saturasinya, highlight/border default sedikit diturunkan, kartu Beranda dirapatkan agar tidak terpotong, lencana "LIRIK CONTOH" tidak menempel tepi, fade pergantian baris.
- **Bug nyata ditemukan dan diperbaiki:** pada halaman Lirik tanpa lirik, lapisan viewport kosong menimpa tombol *Muat file LRC* dan *Cari lagi* sehingga klik mouse tidak sampai (terungkap oleh smoke test baru).

**Terverifikasi di CI:** build 0 error; tes Core 85/85 (+1 tes live LRCLIB = 86/86); smoke Windows lulus semuanya, termasuk hover dengan gerakan kursor nyata, auto-collapse, status lirik loading/error/found melalui server tiruan lokal.
**Diuji dengan LRCLIB sungguhan:** hanya langkah CI "Live LRCLIB endpoint check" (satu lagu terkenal + satu lagu acak). Smoke test UI memakai *server tiruan lokal* (bukan LRCLIB).
**Belum diuji:** perangkat ASUS X409FJ (lihat DEVICE_VALIDATION.md), Spotify nyata, cakupan LRCLIB untuk lagu Anda, hover dengan touchpad/layar sentuh, "mendekati" pill (hanya masuk ke pill yang memicu).

## Tahap 1G — Lirik minimal, kaca lebih menyatu, mode Performance (branch feature/stage-1g-lyrics-glass-performance)

**Akar masalah idle musik:** saat musik berjalan, pill compact menampilkan artwork, judul + artis, jam, visualizer, tombol play, bar progres, dan lirik sekaligus (3 tata letak lirik berbeda). Tidak ada keadaan "hanya lirik", sehingga pill ramai dan lebar berubah mengikuti isi.
**Solusi:** aktivitas baru `MusicMinimal` (Core, `MinimalLyrics.Compute` = fungsi murni dari status musik + pengaturan). Pill hanya berisi satu baris lirik (satu baris, ellipsis, lebar tetap sehingga tidak berubah saat baris berganti, fade selama `LyricsTransition`). Mencari → tiga titik halus (beranimasi hanya saat tampil dan gerakan tidak dikurangi); tidak ketemu → "Lirik tidak tersedia"/"Lirik gagal dimuat" (atau Judul/Tanda sesuai pengaturan); jeda → baris terakhir tetap + "II" samar, tanpa animasi; berhenti → kembali ke idle. Panel terbuka memuat artwork, judul, kontrol, progres, teks status lirik, dan tombol halaman Lirik. Pengaturan baru (tersimpan, file lama tetap terbaca): Lirik minimal on/off, ukuran huruf, durasi transisi, posisi teks (tengah/kiri/kanan), perilaku saat tidak ditemukan. Tata letak lama tetap ada saat opsi dimatikan.

**Kaca:** (1) backdrop wallpaper sebelumnya *menaikkan* saturasi 1,5× → sekarang diturunkan (65% warna dipertahankan, latar tetap terasa); (2) saturasi tint tema dibatasi; (3) rim/border putih dilemahkan; (4) default Balanced lebih transparan (transparansi 0,6, overlay 0,2, border 0,3). Profil **Subtle / Balanced / Premium** menata slider (blur, transparansi, overlay, border, refleksi, bayangan, intensitas); slider tetap bisa diubah dan profil yang tersimpan tidak menimpa slider saat dimuat. Slider **Opasitas kaca** (= 1 − transparansi, hanya latar kaca, bukan teks) dan **Intensitas kaca**. Tidak ada blur terus-menerus baru: backdrop tetap dibuat sekali per perubahan; fallback tanpa backdrop tidak berubah.

**Performance (halaman baru, dari Sistem → "Performa PC"; tidak pernah muncul otomatis):** sumber data tanpa paket NuGet baru — CPU total: `GetSystemTimes`; CPU/RAM NOVA: `Process`; RAM: `GlobalMemoryStatusEx`; nama prosesor: registry; adaptor GPU: DXGI (`IDXGIFactory1`, semua adaptor, renderer perangkat lunak disembunyikan bila ada GPU nyata); utilisasi GPU per adaptor dan memori dedicated/shared terpakai: PDH `GPU Engine` / `GPU Adapter Memory` (per LUID, seperti Task Manager); disk: PDH `PhysicalDisk(_Total)`; jaringan: PDH `Network Interface(*)`. Suhu GPU: **selalu N/A** (Windows tidak punya API tanpa driver vendor; tidak ada angka perkiraan). Sampling hanya saat halaman terbuka (query PDH dibuka/ditutup bersama halaman), di thread latar, interval 1–5 dtk (default 2), tanpa tumpang tindih; data hilang → N/A.

**Terverifikasi di CI (runner Windows, bukan perangkat):** build 0 error; tes Core 101/101 (lirik minimal, geometri, pengaturan, profil kaca, tema, perhitungan RAM, normalisasi, rate/counter reset, parsing instance GPU multi-adaptor, riwayat, ViewModel); smoke Windows: pill lirik-saja mengikuti lagu, jeda, mencari, tidak tersedia, halaman Performance menampilkan CPU/RAM/GPU nyata, N/A suhu, toggle disk/jaringan, profil kaca tersimpan, Restore Defaults.
**Ukuran CI (runner 4 vCPU, bukan X409FJ):** idle ≈ 16–31 ms CPU / 20 dtk; musik diputar ≈ 47–125 ms / 15 dtk; dashboard Performance terbuka ≈ 690 ms / 15 dtk (≈ 4,6% satu core, sampling 2 dtk); dashboard ditutup 0 ms / 10 dtk (sampling berhenti). RAM working set 120–180 MB.
**Batasan jujur:** runner CI tidak punya GPU fisik — hanya "Microsoft Basic Render Driver" terdeteksi, utilisasi GPU N/A. Deteksi Intel UHD + NVIDIA MX230 (dua adaptor) **belum dibuktikan di perangkat**; yang teruji hanya logika agregasi multi-adaptor dengan data sintetis di unit test. Tidak ada klaim performa/suhu GPU.
**Belum diuji:** semuanya di ASUS X409FJ (lihat DEVICE_VALIDATION.md baris C10–C12, K1–K5), tampilan kaca di wallpaper foto nyata terang/gelap.

## Tahap 2A — Mesin auto-hide di Core (branch feature/stage-2a-autohide-core, dari Stage 1G `fac987f`)

Hanya logika Core; **tidak ada** perubahan window, animasi, hit testing, hot zone, atau glass, dan mesin belum dihubungkan ke aplikasi (Tahap 2B). Auto-hide default **OFF** (`AutoHide=false`).
- `Visibility/ActivityRules.cs`: klasifikasi sumber aktivitas — Prevents (musik diputar, pratinjau salat, pengaturan terbuka, dialog, mode keyboard, kursor di dalam), Extends (musik dijeda/dihentikan, halaman Lirik tanpa musik, Performance, notifikasi, interaksi), Neutral (kursor di luar, perubahan tema/DPI). Hanya sumber yang memulai/mengumumkan sesuatu yang boleh membangunkan island tersembunyi.
- `Visibility/AutoHideMachine.cs`: mesin status murni (Visible/Hiding/Hidden/Revealing) dengan jam tersuntik, tanpa timer atau thread. Aksi untuk host: BeginHide, BeginReveal, ReverseHide, RequestCollapse. Layar penuh mengalahkan semuanya; panel terbuka ditutup dulu (sekali) lalu hide setelah jeda 1 dtk; pengaturan yang terbuka menahan island hanya selama ada input (60 dtk); cooldown hover 500 ms; `NextCheck` memberi satu waktu bangun tanpa polling.
- Pengaturan baru (tersimpan, file lama tetap terbaca, ikut Restore Defaults): `AutoHide`, `AutoHideTimeout` (8 dtk, 3–30), `AutoHideSettingsTimeout` (60 dtk, 10–300), `HotZone` (dipakai mulai 2B). Belum ada kontrol UI.
