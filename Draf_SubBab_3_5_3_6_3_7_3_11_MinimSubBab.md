# Draf Saran Susunan Subbab 3.5, 3.6, 3.7, dan 3.11 (Versi Minim Subbab) — Bab 3 Analisis dan Desain

> [!NOTE]
> **Panduan Penggunaan Draf & Penyesuaian Konsistensi `markdownTA.md`:**
> 1. **Penomoran Placeholder:** Penomoran gambar (`Gambar 3.x`) dan tabel (`Tabel 3.x`) pada draf ini diselaraskan dengan gaya Subbab 3.9 (*Storyboard*), 3.10 (*Desain Karakter*), dan 3.11 (*Environtment*) di `markdownTA.md`. Sesuaikan angka `x` secara berurutan mengikuti nomor gambar/tabel terakhir di dokumen Word Bab 3.
> 2. **Tangkapan Layar (`*[Hint Gambar: ...]*`):** Setiap keterangan gambar dilengkapi panduan tangkapan layar spesifik dari *scene* Unity agar memudahkan proses pengisian dokumentasi visual.
> 3. **Catatan Sinkronisasi Bab 3 & Daftar Isi:**
>    - Pada Daftar Isi `markdownTA.md` (baris 144), nomor `3.7.` tertulis *Rencana Implementasi AI*, sedangkan di isi dokumen (baris 718 & 722), *Desain Suara* berada di posisi sebelum *Rencana Implementasi AI*. Pastikan penomoran Daftar Isi diperbarui menjadi: `3.7. Desain Suara`, `3.8. Rencana Implementasi AI`, `3.9. Storyboard`, `3.10. Desain Karakter`, dan `3.11. Environment`.
>    - Pada **poin 1 (Tampilan Menu Utama)** di Subbab 3.5, di implementasi aktual menu utama berisi tombol *New Game*, *Continue*, *Settings*, *Credit*, dan *Exit* (tanpa tombol *Ekstra* seperti pada *Activity Diagram* 3.3.2 di halaman 40). Apabila fitur *Ekstra* tidak disertakan di versi akhir, sesuaikan *Activity Diagram* atau beri keterangan bahwa ringkasan progres telah terintegrasi ke *Quest Journal* serta *Continue Info*.
>    - Pada **Subbab 3.11**, judul asli di `markdownTA.md` tertulis *"Environtment"* (dengan huruf `t` sebelum `m`). Disarankan menyeragamkan ejaan baku bahasa Inggris menjadi **Environment** pada dokumen final agar konsisten dengan Subbab **3.2.3 Lingkungan (Environment)**.
>    - Pada penyebutan nama tokoh utama di beberapa bagian `markdownTA.md` masih ditemukan variasi penulisan *"Minak Sopal"* dan *"Menak Sopal"*; dalam draf ini digunakan bentuk konsisten **"Menak Sopal"** sesuai dengan nama resmi proyek dan penulisan pada Bab 3.2.

---

## 3.5. Tampilan Game

Perancangan tampilan antarmuka (*User Interface / UI*) dan pengalaman pengguna (*User Experience / UX*) pada aplikasi *game* **"Petualangan Menak Sopal"** ditujukan untuk menghadirkan navigasi yang intuitif, responsif pada layar sentuh perangkat *Android*, serta selaras dengan atmosfer cerita rakyat Nusantara. Tata letak antarmuka dirancang untuk orientasi layar lanskap dengan rasio aspek *16:9* dan resolusi referensi kanvas `1920 × 1080` piksel. Secara visual, elemen antarmuka mengadopsi tema klasik bernuansa buku petualangan dan perkamen kuno (*Adventure Book* dan *Ornate Retro UI*) dengan panel berbingkai kayu serta tombol bertekstur kertas. Selama fase eksplorasi dan *cutscene*, antarmuka dirancang agar tetap bersih (*unobtrusive*) dengan mekanisme sembunyi otomatis (*auto-hide*) pada elemen *Heads-Up Display (HUD)* ketika adegan sinematik berlangsung.

Berikut merupakan penjabaran rancangan tampilan pada tiap layar dan antarmuka dalam *game*:

1. **Tampilan Menu Utama (*Main Menu*)**

   Tampilan Menu Utama merupakan gerbang awal yang menyambut pemain saat aplikasi pertama kali dijalankan (*scene* `MainMenu`). Layar ini menampilkan judul dan logo permainan dengan latar belakang suasana pedesaan tradisional, disertai deretan tombol navigasi vertikal yang dikelola oleh `MainMenuManager`:
   - **Tombol *New Game*** (`ButtonStart`): Memulai permainan baru dari awal cerita menuju *scene* pertama (`SceneAwal`). Apabila sistem mendeteksi adanya data simpanan (*save file*) yang sudah ada, aplikasi terlebih dahulu menampilkan panel pop-up konfirmasi (*New Game Confirmation*) guna mencegah penghapusan progres pemain secara tidak sengaja.
   - **Tombol *Continue*** (`ButtonContinue`): Melanjutkan permainan dari titik simpanan terakhir. Tombol ini aktif secara otomatis hanya jika terdapat data simpanan yang tersimpan, serta menampilkan ringkasan informasi (*Continue Info Panel*) yang memuat nama lokasi terakhir (*Village*, *Forest*, atau *Desa Krandon*), waktu penyimpanan, dan jumlah peristiwa cerita (*story events*) yang telah dilalui.
   - **Tombol *Settings*** (`ButtonSetting`): Membuka panel pengaturan audio tanpa meninggalkan halaman Menu Utama.
   - **Tombol *Credit*** (`ButtonCredit`): Mengarahkan pemain ke layar kredit (*CreditScene*) untuk melihat daftar tim pengembang, sumber aset, dan pesan moral cerita.
   - **Tombol *Exit*** (`ButtonExit`): Menghentikan proses aplikasi dan keluar dari *game*.

   *[Hint Gambar: Tangkapan layar halaman Menu Utama (`MainMenu.unity`) dalam orientasi lanskap yang memperlihatkan judul/logo game Menak Sopal, latar belakang, tombol New Game, Continue, Settings, Credit, Exit, serta panel pop-up konfirmasi New Game.]*

   **Gambar 3.x Tampilan Menu Utama (*Main Menu*)**

2. **Tampilan Panel Pengaturan (*Settings Panel*)**

   Panel Pengaturan berfungsi sebagai pusat kontrol preferensi audio pemain yang dapat diakses baik dari Menu Utama maupun dari Menu Jeda saat permainan berlangsung. Melalui komponen `AudioSettingsUI`, panel ini menyediakan tiga bilah geser (*slider*) utama, yaitu:
   - ***Master Volume***: Mengatur tingkat kekerasan suara keseluruhan aplikasi secara global.
   - ***Music Volume***: Mengatur volume musik latar (*Background Music / BGM*) secara independen.
   - ***SFX Volume***: Mengatur volume efek suara (*Sound Effects / SFX*) dari interaksi tombol, langkah, serangan, dan aktivitas lainnya.

   Seluruh perubahan nilai pada *slider* disimpan secara lokal menggunakan `PlayerPrefs` sehingga konfigurasi audio pemain tetap dipertahankan pada sesi permainan berikutnya.

   *[Hint Gambar: Tangkapan layar Panel Pengaturan (`SettingPanel`) yang menampilkan tiga slider volume (Master Volume, Music Volume, dan SFX Volume) beserta tombol tutup (CloseButton).]*

   **Gambar 3.x Tampilan Panel Pengaturan Audio (*Settings Panel*)**

3. **Tampilan Layar Memuat (*Loading Screen*)**

   Layar Memuat dirancang untuk menjaga kelancaran pengalaman transisi ketika pemain berpindah antar-*scene* atau memuat data simpanan. Sistem ini dikendalikan secara asinkron oleh `LoadingManager` dengan efek transisi *fade-in* dan *fade-out*, dilengkapi bilah kemajuan (*progress bar*), indikator persentase (`0%–100%`), serta label status pemuatan secara waktu nyata (*"Memuat Assets..."*, *"Memulai Scene..."*, *"Menyiapkan..."*, hingga *"Selesai memuat!"*). Layar ini juga memastikan seluruh subsistem penting seperti siklus waktu dan manajer NPC telah siap sebelum tirai layar dibuka kembali ke pemain.

   *[Hint Gambar: Tangkapan layar Layar Memuat (`LoadingCanvas`) yang menampilkan bilah progres (progress bar), persentase pemuatan, dan teks status persiapan scene.]*

   **Gambar 3.x Tampilan Layar Memuat (*Loading Screen*)**

4. **Tampilan Gameplay Utama dan HUD (*In-Game HUD*)**

   Selama sesi eksplorasi dan pertarungan pada *scene* utama (`SceneAwal` dan wilayah terkait), layar permainan menyajikan elemen *Heads-Up Display (HUD)* yang ditempatkan di tepi layar agar area pandang tengah tetap leluasa untuk mengamati karakter dan lingkungan:
   - **Indikator Status Pemain (*Health & Stamina Bar*)**: Dikelola oleh `PlayerStatsUI`, terdiri atas bilah kesehatan (*Health Slider*) dan bilah stamina lari (*Stamina Slider*). Kedua indikator ini memiliki mekanisme *fade* kontekstual berbasis *story flag*, sehingga hanya muncul secara halus pada situasi permainan yang membutuhkannya (misalnya saat memasuki area hutan yang memiliki musuh *Slime*).
   - **HUD Objektif Aktif (*Active Objective HUD*)**: Dikelola oleh `ActiveObjectiveHUD`, terletak di sudut layar untuk menampilkan judul misi (*quest*) yang sedang berjalan beserta rincian tugas objektif aktif dan penghitung progres numerik (contoh format: `3/5` saat mengumpulkan material). Elemen ini terhubung langsung dengan sistem *event* misi dan otomatis memudar tersembunyi selama *cutscene* berlangsung.
   - **Peta Mini (*Minimap*)**: Dikelola oleh `MinimapUI` dan `MinimapCamera` menggunakan aset `MinimapRT` (`256 × 256` piksel). *Minimap* menampilkan tampilan atas (*top-down*) area sekitar pemain secara *real-time*, lengkap dengan penanda titik berwarna (*blip*) untuk posisi NPC, musuh, dan target tujuan, serta ikut menghilang otomatis saat adegan sinematik berlangsung.
   - **Kontrol Virtual Layar Sentuh *Android* dan Pintasan Menu**: Menggunakan paket *Control Freak 2* (`CF2-Canvas`) yang menampilkan *virtual joystick* (`joystick_asik`) di sisi kiri bawah untuk pergerakan empat arah, serta gugus tombol aksi di sisi kanan bawah meliputi tombol **Aksi/Interaksi** (`button_aksi`), **Lari/Sprint** (`button_lari`), dan **Serang** (`button_serang`). Di sudut kanan atas tersedia tombol pintasan **Jurnal Misi** (`JournalButton`) dan **Menu Jeda** (`PauseButton`). Selain input sentuh, sistem tetap mendukung kontrol *keyboard* (`W/A/S/D`, `E`, `J`, `Esc`) untuk mempermudah pengujian pada platform desktop.

   *[Hint Gambar: Tangkapan layar tampilan Gameplay Utama pada SceneAwal yang memperlihatkan posisi Menak Sopal di tengah layar, Health & Stamina Bar, Active Objective HUD, Minimap di sudut layar, tombol Jurnal & Pause, serta kontrol virtual Joystick dan tombol aksi Control Freak 2.]*

   **Gambar 3.x Tampilan Gameplay Utama dan *Heads-Up Display* (*In-Game HUD*)**

5. **Tampilan Dialog, Pilihan Interaktif, Monolog, dan Mode Sinematik**

   Karena pendekatan utama *game* ini adalah *quest-driven narrative*, penyajian percakapan dan alur cerita menempati porsi penting dalam desain tampilan:
   - **Panel Dialog dan Pilihan Bercabang (*Dialogue & Choice UI*)**: Dikelola oleh `NPCInteractionSystem` dengan bingkai visual bergaya *Adventure Book* (`DialoguePanel`). Panel ini menampilkan nama pembicara, teks percakapan dengan animasi ketik huruf demi huruf (*typewriter effect*), tombol *Continue* dan *End*, serta wadah pilihan interaktif (*Choice Container*) berupa tombol-tombol opsi keputusan saat pemain dihadapkan pada pilihan moral atau cabang cerita. Di dunia permainan, keberadaan dan kondisi emosi NPC juga ditandai oleh ikon gelembung percakapan (*interaction bubble*) di atas kepala karakter (ikon umum, tanda tanya `?`, tanda seru `!`, hati, atau marah).
   - **Panel Monolog Batin (*Monologue UI*)**: Dikelola oleh `MonologueSystem` dengan kerangka visual seragam agar konsisten secara estetika, menampilkan refleksi batin karakter **"Menak Sopal"** pada momen-momen kunci setelah suatu peristiwa terjadi.
   - **Mode Sinematik *Cutscene* (*Cinematic Mode*)**: Dikelola oleh `CinematicUI` yang memunculkan bilah hitam atas dan bawah (*letterbox*), menyembunyikan seluruh elemen *HUD* permainan secara halus, dan menampilkan petunjuk tombol lewati (*skip prompt*) bagi pemain yang ingin mempercepat adegan.

   *[Hint Gambar: Gabungan tangkapan layar (a) Panel Dialog bertema Adventure Book saat berbicara dengan NPC beserta gelembung interaksi di atas NPC, (b) Tampilan pilihan dialog bercabang (Choice Buttons), dan (c) Tampilan Cutscene dengan bilah hitam letterbox atas-bawah.]*

   **Gambar 3.x Tampilan Dialog Interaktif, Pilihan Cerita, dan Mode *Cutscene***

6. **Tampilan Jurnal Misi (*Quest Journal*)**

   Tampilan Jurnal Misi (`QuestJournalUI`) divisualisasikan menyerupai buku petualangan terbuka yang dilengkapi animasi membuka dan menutup halaman saat dipanggil melalui tombol `JournalButton` atau tombol `J`. Pada sisi halaman kiri terdapat tab penyaring status misi (**Active**, **Completed**, dan **Failed**) beserta daftar judul misi dalam area gulir (*ScrollRect*). Ketika pemain memilih salah satu entri, panel detail pada halaman kanan menampilkan judul misi, tipe misi (*Main* atau *Side*), deskripsi narasi latar belakang, ikon misi, serta daftar objektif beserta penanda status penyelesaiannya. Saat jurnal dibuka, waktu permainan pada siklus siang-malam dijeda sementara agar pemain dapat membaca alur cerita dengan nyaman.

   *[Hint Gambar: Tangkapan layar Jurnal Misi (QuestJournal) dalam kondisi terbuka yang memperlihatkan tab Active/Completed/Failed, daftar quest di sisi kiri, dan detail deskripsi serta daftar objektif di sisi kanan.]*

   **Gambar 3.x Tampilan Jurnal Misi (*Quest Journal*)**

7. **Tampilan Menu Jeda (*Pause Menu*)**

   Menu Jeda (`PauseMenuManager`) muncul sebagai lapisan *overlay* di tengah layar ketika pemain menekan tombol jeda di sudut layar atau tombol `Esc`. Saat panel ini aktif, skala waktu simulasi permainan dihentikan (`Time.timeScale = 0f`) sehingga pergerakan karakter, musuh, dan waktu berhenti sementara. Panel ini memuat empat tombol utama: **Resume** untuk melanjutkan permainan, **Settings** untuk membuka sub-panel pengaturan volume audio, **Main Menu** untuk kembali ke layar pembuka, serta **Exit** untuk keluar dari aplikasi.

   *[Hint Gambar: Tangkapan layar Menu Jeda (PauseCanvas) yang menutupi layar gameplay secara overlay dengan tombol Resume, Settings, Main Menu, dan Exit.]*

   **Gambar 3.x Tampilan Menu Jeda (*Pause Menu*)**

8. **Tampilan Minigame Pengejaran (*Run Scene*)**

   Segmen klimaks pengejaran oleh Mbok Randa Krandon dan warga desa pada *scene* `RunScene` menggunakan antarmuka khusus yang dikelola oleh `ChaseUIManager` dalam format empat jalur horizontal (*4-lane side-scrolling*):
   - **Panel Instruksi Awal (*Instruction Panel*)**: Muncul sebelum lari dimulai (*"Lari dari Kejaran!"*) untuk menjelaskan mekanisme perpindahan jalur (`W/S`, tombol panah, atau tombol sentuh naik/turun) dan sistem jarak aman terhadap pengejar.
   - **Antarmuka Permainan & Kontrol Sentuh Jalur**: Menampilkan tombol virtual **Atas** (`button_up`) dan **Bawah** (`button_down`) pada `CF2-Canvas` agar pemain ponsel *Android* mudah berpindah di antara empat jalur (`Lane 1`–`Lane 4`), serta bilah progres jarak menuju garis finis (`FinishLine`).
   - **Panel Kemenangan dan Kekalahan (*Victory & Defeat Panel*)**: Apabila berhasil mencapai garis finis, muncul panel **Menang** (*"Berhasil Lolos!"*) untuk melanjutkan adegan cerita berikutnya (`afterChase`); sebaliknya, apabila tertangkap pengejar akibat menabrak rintangan berulang kali, muncul panel **Kalah** (*"Tertangkap!"*) yang menyediakan tombol **Retry** (mengulang sesi pengejaran secara bersih) dan **Exit**.

   *[Hint Gambar: Tangkapan layar RunScene yang menampilkan (a) Panel Instruksi awal sebelum berlari, (b) Gameplay 4 jalur dengan tombol navigasi Atas/Bawah di layar sentuh dan progres jarak, serta (c) Panel Menang/Kalah.]*

   **Gambar 3.x Tampilan Minigame Pengejaran (*Run Scene*)**

9. **Tampilan Layar Kredit (*Credit Scene*)**

   Tampilan Layar Kredit (`CreditScene` yang dikelola `EndCreditsUI`) berfungsi sebagai penutup permainan maupun halaman apresiasi yang dapat diakses dari Menu Utama. Layar ini menampilkan daftar peran pengembang, tim produksi, sumber aset, serta ucapan terima kasih kepada Kabupaten Trenggalek yang bergulir perlahan dari bawah ke atas layar. Pemain dapat mempercepat guliran teks (*fast-forward*) dengan menahan sentuhan pada layar sentuh (atau tombol `Space`) maupun langsung melompat ke akhir (`Skip`). Pada bagian akhir guliran, kalimat penutup **"TERIMA KASIH TELAH BERMAIN"** akan berhenti tepat di tengah layar, diikuti kemunculan tombol **Kembali** dengan animasi *fade-in* untuk mengarahkan pemain kembali ke Menu Utama.

   *[Hint Gambar: Tangkapan layar CreditScene yang memperlihatkan teks kredit bergulir vertikal dengan latar gelap serta tombol Kembali di akhir guliran.]*

   **Gambar 3.x Tampilan Layar Kredit (*Credit Scene*)**

**Tabel 3.x Ringkasan Pemetaan Komponen Antarmuka (*UI/HUD*) Game Menak Sopal**

| No | Layar / Tampilan | Komponen Pengelola | Elemen & Fungsi Utama |
| :-: | :--- | :--- | :--- |
| 1 | Menu Utama (*Main Menu*) | `MainMenuManager` | Tombol *New Game*, *Continue* (beserta ringkasan *save*), *Settings*, *Credit*, *Exit*, dan pop-up konfirmasi timpa data. |
| 2 | Panel Pengaturan | `AudioSettingsUI` | Pengaturan 3 kanal suara (*Master*, *Music*, *SFX*) berbasis *slider* yang tersimpan otomatis pada `PlayerPrefs`. |
| 3 | Layar Memuat (*Loading*) | `LoadingManager` | Transisi *fade*, *progress bar*, persentase muat, dan teks status inisialisasi subsistem secara asinkron. |
| 4 | Gameplay *HUD* | `PlayerStatsUI`, `ActiveObjectiveHUD`, `MinimapUI`, *Control Freak 2* | *Health/Stamina bar* berbasis *flag*, penunjuk objektif aktif, *minimap* real-time, serta *virtual joystick* dan tombol aksi *Android*. |
| 5 | Dialog, Monolog & Sinematik | `NPCInteractionSystem`, `MonologueSystem`, `CinematicUI` | Bingkai dialog *Adventure Book*, efek *typewriter*, tombol pilihan cerita bercabang, monolog batin, dan *letterbox* sinematik. |
| 6 | Jurnal Misi (*Quest Journal*) | `QuestJournalUI` | Buku catatan misi dengan animasi buka/tutup, filter tab (*Active/Completed/Failed*), dan rincian objektif. |
| 7 | Menu Jeda (*Pause Menu*) | `PauseMenuManager` | Menjeda simulasi permainan (`Time.timeScale = 0`), opsi *Resume*, *Settings*, *Main Menu*, dan *Exit*. |
| 8 | Minigame Pengejaran | `ChaseUIManager` | Panel instruksi awal, tombol navigasi jalur Atas/Bawah, bilah progres finis, serta panel hasil *Victory* dan *Defeat (Retry/Exit)*. |
| 9 | Layar Kredit (*Credits*) | `EndCreditsUI` | Guliran teks kredit otomatis dengan fitur *fast-forward*, *skip*, pemberhentian pesan akhir di tengah layar, dan tombol *Kembali*. |

---

## 3.6. Desain Grafis

Salah satu komponen yang krusial dalam pengembangan perangkat lunak adalah desain grafis, terutama dalam pengembangan aplikasi *game*. Desain grafis berperan membentuk identitas visual, memperjelas keterbacaan objek maupun antarmuka di layar perangkat bergerak, serta menyampaikan suasana emosional dari cerita rakyat **"Asal Usul Nama Trenggalek"** kepada pemain.

Berikut adalah rincian perancangan aspek grafis pada *game* **"Petualangan Menak Sopal"**:

1. **Gaya Visual dan Perspektif Kamera**

   *Game* **"Petualangan Menak Sopal"** mengusung gaya visual ***2D Pixel Art*** bergaya retro-klasik yang memberikan kesan hangat, ringan dijalankan pada perangkat *Android*, sekaligus mampu menampilkan detail arsitektur pedesaan dan karakter dengan karakterisasi yang kuat. Seluruh aset *sprite* dan *tilemap* diimpor menggunakan mode penyaringan ***Point (no filter)*** (`filterMode: 0`) untuk menjaga ketajaman tepi piksel tanpa efek buram (*anti-aliasing blur*). Dari sisi sudut pandang, permainan menggunakan dua perspektif kamera:
   - ***2D Top-Down (Bird's-Eye View)***: Digunakan pada seluruh *scene* eksplorasi utama (`SceneAwal`, `SceneBangunDam`, `SceneDesaKrandon`, dan `SpiritualPlane`) agar pemain dapat mengamati tata ruang desa, aliran sungai, ladang, serta pergerakan NPC dari sudut pandang atas sedikit miring. Skala grid standar menggunakan ***16 Pixels Per Unit (PPU)*** untuk aset lingkungan *tilemap* dan ***17 PPU*** untuk aset kustom tokoh mitologis berukuran khusus.
   - ***2D Side-Scrolling***: Digunakan secara khusus pada *scene* minigame pengejaran (`RunScene`), menampilkan lintasan horizontal empat jalur dari sudut pandang samping untuk menegaskan kecepatan gerak dan arah datangnya rintangan.

2. **Palet Warna dan Identitas Visual UI**

   Pemilihan palet warna disesuaikan dengan perubahan suasana naratif di setiap fase cerita serta fungsi keterbacaan antarmuka:
   - **Zona Desa dan Padepokan (Suasana Normal)**: Didominasi warna alam yang hangat dan membumi, seperti hijau dedaunan, cokelat kayu bangunan tradisional Jawa, dan warna tanah kekuningan untuk merepresentasikan lingkungan Padepokan Sinawang dan pemukiman Trenggalek.
   - **Zona Krisis Air dan Konflik**: Menggunakan variasi ubin tanah yang lebih gelap dan gersang (*DarkerGround*), serta kontras warna air sungai yang surut sebelum bendungan berhasil dibangun.
   - **Zona Alam Spiritual (*Spiritual Plane*)**: Menggunakan palet warna dingin dan mistis berupa kombinasi biru malam keunguan (`#333366` hingga `#B3B3CC` pada pencahayaan/kabut) guna membedakan dimensi gaib dari dunia nyata secara instan.
   - **Identitas Visual Antarmuka (UI)**: Mengombinasikan tekstur perkamen tua, warna cokelat tua kayu, dan aksen emas/retro dari kumpulan tema *Adventure Book* dan *Ornate Retro UI* (`BrownFantasyUISheet`, `OrnateRetroUISheet`, dan varian palet lainnya). Elemen bingkai panel menggunakan teknik pemotongan *9-slice* agar sudut bingkai tetap proporsional saat ukuran panel menyesuaikan berbagai resolusi layar *Android*.

3. **Tipografi**

   Agar teks dialog, deskripsi misi, dan indikator status tetap terbaca tajam di layar ponsel berukuran kecil hingga resolusi *Full HD* (`1920 × 1080`), sistem tipografi menggunakan komponen ***TextMeshPro*** berbasis teknik *Signed Distance Field (SDF)*. Jenis huruf yang digunakan terdiri atas dua *font* bergaya piksel-klasik:
   - **`DungeonFont`** (`DungeonFont SDF`): Digunakan sebagai *display font* untuk judul panel, tajuk menu, dan label penting agar menonjolkan nuansa petualangan klasik.
   - **`monogram`** (`monogram SDF`): Digunakan untuk isi teks dialog percakapan, monolog batin, daftar objektif *quest*, dan informasi *HUD* karena memiliki proporsi huruf piksel yang ringkas dan mudah dibaca dalam paragraf pendek.

4. **Perancangan Aset Sprite dan Sistem Animasi**

   Produksi aset visual dilakukan dengan memadukan pembuatan *sprite* kustom melalui perangkat lunak ***Aseprite*** serta penyesuaian aset *pixel art* modular dari paket *Super Retro Collection*, *ElvGames (Fantasy Dreamland)*, dan *Adventure Book UI*. Aset yang dirancang khusus menggunakan *Aseprite* berfokus pada entitas kunci cerita rakyat yang belum tersedia pada paket umum, seperti sosok **Buaya Putih** (`crocodile_white-sheet.png`), **Gajah Putih** (`elephant.png`), objek **Kepala Gajah Putih** (`elephant_head.aseprite`), serta penyesuaian busana tokoh lokal Jawa.

   Seluruh karakter dan objek hidup dianimasikan menggunakan sistem ***Unity Mecanim Animator*** berbasis *sprite sheet* dengan cakupan animasi sebagai berikut:
   - **Karakter Utama (*Menak Sopal*)**: Memiliki set animasi lengkap empat arah hadap (*up, down, left, right*) mencakup kondisi diam (*idle* dan *breath idle*), berjalan (*walk*), berlari (*run*), menyerang (*attack*), terkena serangan (*hit*), menunduk/hormat (*bow*), serta animasi tumbang (*dead*).
   - **NPC, Makhluk Mitos, dan Musuh**: Animasi gerak empat arah dan diam untuk para warga, murid padepokan, Ki Ageng Sinawang, Mbok Randa, Gajah Putih, Buaya Putih, serta musuh *Slime* di area hutan.
   - **Karakter Mode Pengejaran (*RunScene*)**: Animasi lari berkelanjutan menghadap samping untuk *Menak Sopal* (`playerRun`) dan rombongan pengejar (`chaser`).
   - **Animasi Objek Lingkungan & UI**: Animasi aliran air sungai, nyala api unggun, kelap-kelip obor dan lampu jalan, serta animasi pembukaan/penutupan buku pada UI Jurnal Misi dan Panel Dialog.

5. **Pipeline Rendering, Pencahayaan Dinamis, dan Efek Visual (*VFX*)**

   Aplikasi ini dibangun di atas ***Unity Universal Render Pipeline (URP) 2D*** (`2D URP_Renderer`) dengan konfigurasi *Transparency Sort Mode* pada sumbu custom `(0, 1, 0)`. Pengaturan ini membuat urutan gambar (*sorting order*) objek dihitung secara otomatis berdasarkan posisi sumbu-Y, sehingga karakter akan tampak berada di belakang pohon atau atap rumah saat berjalan di sisi atasnya, dan tampil di depan saat berada di sisi bawahnya.

   Untuk memperkuat atmosfer, diterapkan pula beberapa subsistem visual berikut:
   - **Siklus Siang–Malam Dinamis (*Day-Night Cycle*)**: Dikelola oleh `DayNightCycle` yang mengendalikan warna dan intensitas *Global Light 2D* menggunakan interpolasi *SmoothStep* melintasi empat fase waktu (*Sunrise*, *Day*, *Sunset*, dan *Night*). Pada eksplorasi normal, waktu diatur dalam mode *daylight loop* (berputar di rentang pukul `07.00–15.00`), sedangkan pada adegan mistis seperti *Spiritual Plane*, waktu dikunci ke fase malam (`20.00`) untuk membangun suasana gelap dan sakral.
   - **Pencahayaan Lokal Otomatis (*SpotLight 2D*)**: Dikelola oleh `SpotLight2DManager` dan *SmartLighting2D* untuk mengumpulkan sumber cahaya ber-tag lampu, obor (*Torch*), dan api (*Fire*) secara otomatis. Sumber cahaya ini menyala halus saat memasuki jam malam (pukul `18.00–06.00`) serta mendukung efek kerlip api (*flicker effect*).
   - **Efek Kabut Bergerak (*Animated Fog Shader*)**: Untuk menghadirkan kesan mistis di Alam Spiritual dan tepian sungai, dirancang *shader* HLSL kustom bernama `Custom/AnimatedFog2D` yang dikendalikan oleh skrip `FogController`. *Shader* ini membangkitkan tekstur kabut prosedural berlapis (*multi-layer*) menggunakan algoritma *Fractal Brownian Motion (FBM)* dengan kepadatan (*density*), warna, skala *noise*, dan kecepatan gulir yang dapat diatur secara dinamis.
   - **Efek Kamera Sinematik**: Menggunakan paket *Cinemachine* dengan pembatas area kamera (*Polygon/Composite Confiner*) agar kamera tidak menyorot area kosong di luar peta, serta modul getaran kamera (`CameraShake`) dengan empat tingkat kekuatan (*Light*, *Medium*, *Heavy*, dan *Explosion*) yang digunakan saat bendungan ambrol atau momen kemunculan Buaya Putih.

*[Hint Gambar: Kolase dokumentasi desain grafis berisi (a) Contoh sprite sheet animasi 4 arah Menak Sopal dan aset kustom Aseprite Buaya Putih & Gajah Putih, (b) Contoh palet warna siang desa vs suasana malam + efek shader AnimatedFog2D pada SpiritualPlane, dan (c) Sampel font DungeonFont & monogram.]*

**Gambar 3.x Contoh Desain Aset *Sprite*, Tipografi, dan Pencahayaan Grafis**

**Tabel 3.x Spesifikasi Teknis Desain Grafis Game Menak Sopal**

| No | Aspek Grafis | Spesifikasi / Implementasi | Keterangan Penggunaan |
| :-: | :--- | :--- | :--- |
| 1 | Gaya & Resolusi Kanvas | *2D Pixel Art*, Referensi *1920 × 1080* (16:9) | Mode filter *Point (no filter)*, `16 PPU` (*tilemap*) & `17 PPU` (aset kustom). |
| 2 | Perspektif Kamera | *2D Top-Down* & *2D Side-Scrolling* | *Top-down* untuk eksplorasi cerita; *side-scrolling* 4 jalur untuk `RunScene`. |
| 3 | Perangkat Produksi Aset | *Aseprite*, paket *Super Retro*, *ElvGames*, *Adventure Book UI* | Aset kustom Buaya Putih, Gajah Putih, dan komponen antarmuka *9-slice*. |
| 4 | Tipografi | *TextMeshPro SDF* (`DungeonFont` & `monogram`) | `DungeonFont` untuk judul/header; `monogram` untuk dialog, jurnal, dan HUD. |
| 5 | *Rendering & Sorting* | *Unity URP 2D* (`TransparencySortMode` CustomAxis `Y`) | Kedalaman visual otomatis saat karakter berada di depan/belakang objek. |
| 6 | Pencahayaan & *VFX* | `DayNightCycle`, `SpotLight2DManager`, `Custom/AnimatedFog2D`, `CameraShake` | Transisi siang/malam, lampu/obor malam otomatis, kabut FBM, dan getar layar. |

---

## 3.7. Desain Suara

Desain suara pada *game* **"Petualangan Menak Sopal"** dirancang untuk memperkuat imersi pemain dalam latar pedesaan Jawa tradisional, menuntun dinamika emosi dari suasana damai menuju ketegangan konflik hingga rekonsiliasi, serta memberikan umpan balik auditif yang jelas terhadap setiap aksi pemain di layar sentuh maupun *keyboard*.

Berikut merupakan komponen utama dalam rancangan sistem dan aset audio permainan:

1. **Arsitektur dan Mekanisme Manajemen Audio**

   Pengelolaan seluruh suara dalam permainan dikendalikan secara terpusat oleh kelas `AudioSystem` yang bersifat *Singleton* persisten (`DontDestroyOnLoad`) sehingga pemutaran musik tidak terputus secara mendadak saat perpindahan *scene*. Arsitektur desain suara mencakup lima mekanisme utama:
   - **Pemisahan Kanal Musik dan Efek Suara**: Kanal *BGM* menggunakan `AudioSource` khusus yang berulang (*loop*), sedangkan kanal *SFX* menggunakan mekanisme ***Object Pooling*** dengan jumlah awal 10 instans `AudioSource` (dapat bertambah otomatis sesuai kebutuhan). Penggunaan *object pooling* bertujuan mencegah lonjakan alokasi memori (*garbage collection spike*) ketika banyak efek suara dipicu bersamaan pada perangkat *Android*.
   - **Transisi Musik Halus (*Crossfade*)**: Pergantian musik latar antar-suasana dilakukan melalui korutin `CrossFadeMusic` yang menurunkan volume trek lama secara bertahap (*fade-out*) sebelum memutar dan menaikkan volume trek baru (*fade-in*).
   - **Basis Data Suara Terstruktur (*SoundLibrary*)**: Daftar efek suara dikelola dalam aset *ScriptableObject* (`SFXSoundLibrary.asset`) berupa kumpulan *SoundGroup*. Setiap grup mendukung variasi acak (*random clip*) serta pengacakan rentang *volume* dan *pitch* (*volumeVariance* dan *pitchVariance*) guna menghindari kesan repetitif.
   - **Pemicu Audio Kontekstual Multi-Jalur**: Pemutaran musik dan efek suara dipicu melalui empat mekanisme, yaitu *Scene-Based Trigger* oleh `GameSystemsManager` saat *scene* baru dimuat (musik lobi di `MainMenu`, musik cepat di `RunScene`, musik damai di *scene* eksplorasi), *Spatial Trigger* melalui komponen `MusicZone` (`Collider2D` bertipe *Trigger*), *Event-Driven & Cutscene Mapping* melalui `AudioEventMapper` (*Quest*, *Flag*, *NPC*, *Enemy*) serta langkah *cutscene* (`PlayMusic`, `PlaySound`, `StopMusic`), dan *UI Interaction Trigger* melalui komponen `PlaySoundOnClick` serta klip audio khusus pada `QuestJournalUI`, `NPCInteractionSystem`, dan `MonologueSystem`.
   - **Kontrol Volume Tiga Kanal**: Pengguna dapat menyesuaikan level suara *Master*, *Music*, dan *SFX* secara terpisah melalui panel pengaturan, di mana volume efektif dihitung sebagai perkalian kanal dengan volume *Master* dan disimpan pada `PlayerPrefs`.

2. **Rancangan Musik Latar (*Background Music / BGM*)**

   Musik latar dipilih untuk mewakili empat suasana naratif utama dalam kisah Menak Sopal: suasana menu pembuka, kehidupan pedesaan yang tenang, ketegangan alam gaib, serta momen pengejaran dan konfrontasi.

   **Tabel 3.x Pemetaan Musik Latar (*BGM*) Game Menak Sopal**

   | No | Nama Aset / Klip Audio | Konteks Penggunaan (*Scene* / Momen) | Karakteristik & Tujuan Atmosfer |
   | :-: | :--- | :--- | :--- |
   | 1 | `PagidiSawah_menu_music.mp3` | Layar Menu Utama (`MainMenu`) | Bernuansa pagi pedesaan yang asri dan hangat untuk menyambut pemain sebelum memulai petualangan. |
   | 2 | `Peaceful_Town.mp3` | Eksplorasi `SceneAwal`, Desa Krandon, *cutscene* pasca-bendungan (`transisiKali2`), dan resolusi akhir (`afterChase`) | Melodi tenang dan harmonis yang menggambarkan keseharian warga desa, gotong royong, serta kedamaian setelah rekonsiliasi. |
   | 3 | `spiritual.mp3` | Alam Spiritual (`SpiritualPlane`), *cutscene* transisi gaib (`transisiSpritual`), dan variasi `eerie_music` (*pitch* `0,85`) | Nuansa pelan, hening, dan mistis untuk menegaskan pertemuan batin Menak Sopal dengan Buaya Putih penjaga sungai. |
   | 4 | `Warrior_Fight-G.mp3` | Minigame pengejaran (`RunScene`) dan adegan konfrontasi kemarahan Mbok Randa (`cegatMC`) | Bertempo cepat, berenergi tinggi, dan penuh ketegangan untuk memacu adrenalin pemain saat berlari menghindari pengejar. |

3. **Rancangan Efek Suara (*Sound Effects / SFX*)**

   Efek suara dirancang sebagai umpan balik langsung atas interaksi antarmuka, aksi fisik karakter, serta penanda perkembangan misi. Pada `SFXSoundLibrary.asset`, grup efek suara dipetakan berdasarkan kategori penggunaannya sebagaimana dirangkum pada tabel berikut:

   **Tabel 3.x Pemetaan Efek Suara (*SFX*) Game Menak Sopal**

   | No | Kategori | Nama Grup / Komponen | Aset Audio / Sumber | Pemicu & Fungsi Umpan Balik |
   | :-: | :--- | :--- | :--- | :--- |
   | 1 | Navigasi & Tombol *UI* | `click`, `confirm`, `cancel` (`PlaySoundOnClick`) | `controller_button_press_2.wav`, `abs-confirm-1.mp3`, `abs-cancel-1.mp3`, `abs-pointer-1.mp3` | Memberikan respons taktil saat menekan, menyetujui, atau membatalkan pilihan pada tombol menu dan pop-up. |
   | 2 | Jurnal, Dialog & Monolog | `QuestJournalUI`, `NPCInteractionSystem`, `MonologueSystem` | Klip buka/tutup buku, balik halaman, *choice hover/select*, dan *typewriter* | Menguatkan identitas visual *Adventure Book* saat membuka jurnal/dialog dan efek ketik teks monolog batin. |
   | 3 | Aksi & Pertarungan | `attack`, `monster_attack`, `hurt`, dan *footstep* | `swipe.wav`, `punch_2.wav`, dan klip langkah/benturan | Memberikan sinyal serangan tebasan pemain/monster serta indikasi saat karakter menerima kerusakan atau bergerak. |
   | 4 | Progresi Misi & Peristiwa | `questStarted`, `questDone`, `objectiveStarted`, `objectiveDone`, serta audio *cutscene* | `AudioEventMapper` & `SFXSoundLibrary` | Menandai dimulainya atau selesainya misi/objektif, serta peristiwa dramatis seperti suara ledakan/ambrolnya bendungan bersama *Camera Shake*. |

*[Hint Gambar: Bagan alur arsitektur AudioSystem (dari Event/UI/MusicZone -> SoundLibrary -> MusicSource & SFX Pool -> Output Volume Settings) beserta tangkapan layar Inspector komponen AudioSystem dan SFXSoundLibrary.asset di Unity.]*

**Gambar 3.x Arsitektur Pengelolaan Audio dan Konfigurasi *SoundLibrary***

---

## 3.11. Environtment

*Environment* dalam *game* merujuk pada keseluruhan rancangan ruang bermain beserta elemen visual yang mencakup latar belakang, tata letak bangunan dan alam, batas navigasi, serta objek pendukung yang berinteraksi dengan pemain maupun *NPC*. Subbab ini melengkapi gambaran umum pada Subbab 3.2.3 dengan memetakan secara rinci struktur lapisan *tilemap*, pembagian zona wilayah cerita rakyat **"Asal Usul Nama Trenggalek"**, serta perubahan kondisi lingkungan secara dinamis sepanjang alur cerita. Pemetaan *environment* ini menjadi acuan utama dalam penyusunan setiap *scene* di *Unity*.

Berikut adalah penjabaran rancangan *environment* pada *game* **"Petualangan Menak Sopal"**:

1. **Struktur Lapisan Tilemap dan Tata Letak Dunia**

   Seluruh area eksplorasi *top-down* dibangun di atas sistem ***Unity Grid dan Tilemap*** dengan ukuran sel standar `1 × 1` unit dunia (setara `16 × 16` piksel per ubin dari paket *Super Retro Collection*). Guna memastikan kedalaman visual yang rapi serta pemisahan fungsi tabrakan (*collider*) dan jalur navigasi (*pathfinding*), penyusunan peta dibagi ke dalam lima lapisan hierarkis:
   - **Lapisan Dasar Permukaan (*Ground & DarkerGround*)**: Membentuk daratan utama meliputi hamparan rumput pedesaan, jalan setapak penghubung antar-area, kontur undakan/tangga (*Stairs*), serta zona tanah gersang (*DarkerGround*) yang menggambarkan dampak kekeringan.
   - **Lapisan Perairan (*River / Water*)**: Menampung aliran Sungai Bagong beserta tepiannya. Lapisan ini dipisahkan antara kondisi sungai surut (`RiverBefore`) dan sungai berair lancar (`RiverAfter`).
   - **Lapisan Dekorasi Permukaan (*Decor, Decor1, Decor2*)**: Berisi detail lingkungan yang memperkaya suasana pedesaan tradisional, seperti petak pertanian, pagar kayu, bebatuan (`rock_12`), gerabah tanah liat (`pot_02`), tumpukan balok kayu (`wood_5`), dan penempatan material proyek pembangunan bendungan (`MaterialsDam`).
   - **Lapisan Struktur, Vegetasi, dan Pencahayaan (*Structures, Trees, & Lamps*)**: Menempatkan bangunan rumah warga, kompleks Padepokan Sinawang, Sumur Tua, struktur bendungan (`DamSite`, `DamBroken`, `Dam` / `BuiltDam`), pepohonan rindang (`Trees`), serta sumber cahaya lokal seperti lampu desa (`Lamps`), obor (`Torch`), dan api unggun (`Fire`). Penyortiran render karakter terhadap pepohonan dan bangunan diatur secara otomatis berdasarkan sumbu-Y (*Y-axis sorting*).
   - **Lapisan Atmosfer dan Pembatas Kamera (*FogLayer & Confiners*)**: Menambahkan lapisan kabut prosedural (`FogLayer`) pada area mistis serta objek batas poligon (*Camera Confiner*) seperti `WorldConfiner`, `HutanConfiner`, dan `KrandonConfiner` agar sorotan kamera *Cinemachine* tetap terkunci di dalam area yang valid.

2. **Pemetaan Zona dan Area Permainan**

   Dunia permainan **"Petualangan Menak Sopal"** dipetakan ke dalam enam zona lingkungan utama yang masing-masing merepresentasikan tahapan naratif dan kebutuhan *gameplay* yang berbeda:
   - **Zona Padepokan Sinawang dan Desa Awal (`SceneAwal`)**: Merupakan area pembuka tempat tinggal Menak Sopal, Ki Ageng Sinawang, dan Raden Ayu Saraswati. Di zona ini terdapat halaman utama padepokan (`PadepokanCourtyard`), area latihan (`TrainingGrounds`), area kerja (`WorkAreaPadepokan`), pemukiman warga desa yang terdampak kemarau, serta **Sumur Tua** di pinggiran desa tempat konflik perebutan air bermula.
   - **Zona Bantaran Sungai Bagong dan Bendungan (`SceneAwal` – `DamSite` & `SceneBangunDam`)**: Area tepian sungai tempat Menak Sopal melakukan investigasi debit air dan mengoordinasikan proyek pembangunan bendungan bersama para pemuda dan murid padepokan. Zona ini menampung struktur bendungan dalam fase pembangunan, fase rusak/jebol, hingga fase berdiri kokoh.
   - **Zona Alam Spiritual (`SpiritualPlane`)**: Dimensi gaib yang diakses saat Menak Sopal bersemedi untuk menyelidiki penyebab ambrolnya bendungan. Lingkungan ini berlatar malam gelap penuh kabut mistis (`FogLayer`) dengan medan pertarungan terbuka dan titik kemunculan roh penjaga sungai, **Buaya Putih** (`BuayaSpawn`).
   - **Zona Hutan Perbatasan (`SceneHutan` / sub-zona `HutanConfiner`)**: Wilayah hutan rimbun yang menjadi penghubung menuju Desa Krandon sekaligus lokasi pengumpulan sumber daya kayu/batu dan area pertempuran melawan musuh *Slime* (`enemiesHutan`).
   - **Zona Desa Krandon (`SceneDesaKrandon` / sub-zona `KrandonConfiner`)**: Wilayah desa tetangga yang ditandai gerbang masuk (`KrandonEntrance`), deretan rumah penduduk, kediaman tokoh **Mbok Randa Krandon**, serta area kandang/penempatan **Gajah Putih** (`TempatGajah` / `GajahSpawn`).
   - **Zona Jalur Pengejaran (`RunScene`)**: Lingkungan khusus bertipe *side-scrolling* lanskap yang dibagi menjadi empat lajur jalan pedesaan paralel (`Lane 1` hingga `Lane 4`), dikelilingi pepohonan dan lampu pinggir jalan. Zona ini menjadi arena pelarian Menak Sopal dari kejaran Mbok Randa dan warga dengan rintangan dinamis (`ObstaclePool`) menuju garis akhir perairan (`FinishLine`).

   **Tabel 3.x Pemetaan Zona Lingkungan, Elemen Visual, dan Fungsi *Gameplay***

   | No | Nama Zona / *Scene* | Elemen Visual & Objek Utama | Fungsi dalam Alur Cerita & *Gameplay* |
   | :-: | :--- | :--- | :--- |
   | 1 | Padepokan Sinawang & Desa Awal (`SceneAwal`) | Kompleks padepokan, rumah warga, Sumur Tua, gerabah, ladang kering, *Torch* & *Lamps*. | Pengenalan kontrol, interaksi NPC, penemuan krisis kekeringan, perekrutan relawan, dan adegan rekonsiliasi akhir. |
| 2 | Bantaran Sungai & Bendungan (`DamSite` / `SceneBangunDam`) | Aliran sungai (`RiverBefore`/`RiverAfter`), material kayu & batu (`MaterialsDam`), struktur `DamBroken` & `Dam`. | Lokasi investigasi kekeringan, pengumpulan material, pembangunan bendungan, dan prosesi penyerahan syarat kepada Buaya Putih. |
| 3 | Alam Spiritual (`SpiritualPlane`) | Lantai dimensi gelap, pencahayaan malam terkunci, lapisan kabut `AnimatedFog2D`, titik `BuayaSpawn`. | Arena uji batin Menak Sopal menghadapi rintangan dan berdialog dengan Buaya Putih mengenai syarat kepala gajah putih. |
| 4 | Hutan Perbatasan (`SceneHutan` / `HutanConfiner`) | Kanopi pohon rapat (`Trees`), semak, *ground* hutan, area *spawn* musuh `Slime`. | Jalur penjelajahan menuju Desa Krandon serta arena aksi pertarungan dan pengumpulan bahan bangunan. |
| 5 | Desa Krandon (`SceneDesaKrandon` / `KrandonConfiner`) | Gerbang desa (`KrandonEntrance`), pemukiman Krandon, rumah Mbok Randa, area Gajah Putih (`TempatGajah`). | Lokasi pencarian informasi dan negosiasi peminjaman Gajah Putih kepada Mbok Randa Krandon. |
| 6 | Jalur Pengejaran (`RunScene`) | Lintasan tanah 4 lajur (`Lane1–Lane4`), pepohonan tepi jalan, obyek rintangan, dan `FinishLine`. | Arena *minigame* pelarian Menak Sopal dari kejaran warga Krandon sebelum terjun menyelamatkan diri ke sungai. |

3. **Perubahan Lingkungan Dinamis dan Transisi Antar-Area**

   Untuk mendukung penyampaian cerita secara visual, lingkungan permainan tidak bersifat statis, melainkan mengalami perubahan objek yang dikendalikan oleh sistem penanda cerita (*Flag-Driven Environmental Changes*):
   - **Transformasi Kondisi Sungai dan Bendungan**: Sebelum proyek bendungan tuntas, objek yang aktif pada peta adalah sungai surut (`RiverBefore`) dan struktur bendungan rusak (`DamBroken`). Ketika *flag* pembangunan aktif, tumpukan material konstruksi (`MaterialsDam`) dimunculkan di lokasi kerja, dan setelah syarat Buaya Putih terpenuhi serta bendungan rampung, struktur `DamBroken` berganti menjadi bendungan utuh (`BuiltDam`) disertai aktifnya objek `RiverAfter` yang menampilkan aliran air penuh mengairi desa.
   - **Aktivasi Atmosfer Mistis**: Ketika *flag* `fog_active` dipicu pada fase spiritual, komponen `FogLayer` otomatis diaktifkan bersama pergeseran pencahayaan ke mode malam.
   - **Mekanisme Perpindahan Zona dan Sub-Area**: Perpindahan antar-wilayah dalam peta utama menggunakan efek *fade-to-black* yang memindahkan posisi karakter sekaligus mengganti *Camera Confiner* aktif. Khusus untuk memasuki **Alam Spiritual** (`SpiritualPlane`), sistem memuat *scene* secara aditif (*additive scene loading*) sembari menonaktifkan sementara objek induk peta utama (`SceneRoot` beserta komponen `Light2D` dunia utama) di memori. Pendekatan ini menjaga agar status posisi NPC dan progres dunia nyata di `SceneAwal` tetap utuh ketika Menak Sopal kembali dari dimensi spiritual.

*[Hint Gambar: Rangkaian gambar pemetaan environment meliputi (a) Peta tata letak keseluruhan wilayah utama di SceneAwal (Padepokan, Desa, Sumur Tua, Sungai, Hutan, dan jalur Krandon) beserta batas Confiner, (b) Perbandingan visual kondisi Sungai & Bendungan sebelum (DamBroken/RiverBefore) dan sesudah berdiri kokoh (BuiltDam/RiverAfter), (c) Suasana berkabut di SpiritualPlane, dan (d) Peta lintasan 4 jalur pada RunScene.]*

**Gambar 3.x Pemetaan *Environtment* Game Menak Sopal**
