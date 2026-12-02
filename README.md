# Planner

Perencana utang dan arus kas pribadi (pengganti `Debt_Planning.xlsx`). Tiap akun punya data
sendiri; akun dibuat lewat halaman **Daftar** (`/daftar`).
Spesifikasi teknis: [`docs/specs/debt-planner.md`](docs/specs/debt-planner.md).

```
backend/    API .NET 10 (Planner.slnx)
frontend/   Next.js 16 (standalone) + Tailwind + TanStack Query
seed/       seed.example.json (di git); seed.json + expected.local.json = data asli, lokal saja
deploy/     Caddyfile.local + proposal file untuk repo infra (deploy/srv)
```

### Fitur singkat

- **Sesuaikan saldo** (Dashboard dan Catat): isi saldo nyata yang dipegang beserta tanggalnya
  (default sehari sebelum tanggal batas gaji, atau hari ini bila sudah lewat). Server menghitung
  saldo tercatat pada tanggal itu dan menyimpan selisihnya sebagai penyesuaian di bulan anggaran
  tanggal tersebut. Penyesuaian menggeser realisasi, saldo sekarang, dan proyeksi (Summary,
  Dashboard, Simulasi), tidak muncul sebagai tagihan atau di Rencana, dan bisa dihapus dari
  riwayat (atau "Urungkan" tepat setelah disimpan). Mulai 3 hari sebelum batas gaji sampai hari
  H, Dashboard menampilkan pengingat "Cek saldo sebelum gajian". Detail:
  [`docs/specs/penyesuaian-saldo.md`](docs/specs/penyesuaian-saldo.md).
- **Ekspor Markdown untuk AI** (halaman Ekspor): rentang bulan rencana (default 12 bulan ke
  depan, maks. 36) dan transaksi (default 3 bulan terakhir, maks. 24) bisa dipilih; rentang yang
  sama dipakai untuk unduh maupun salin ke clipboard. Penyesuaian saldo ikut di ekspor CSV,
  xlsx, dan Markdown.

### Data pribadi: hanya lokal

Berisi angka keuangan asli, jadi **di-ignore git dan tidak pernah masuk image**:
`seed/seed.json`, `seed/expected.local.json`, `docs/PRD_Debt_Planner.md`,
`docs/Seed_Data_Debt_Planner.md`, `docs/specs/debt-planner.md`, dan `.claude/`.
Yang di-commit: `seed/seed.example.json`, `tools/`, `tests/fixtures/`. Simpan salinan
file-file lokal itu di tempat aman sendiri (password manager / backup terenkripsi);
git tidak menyimpannya.

Test penerimaan opsional: kalau `seed/seed.json` **dan** `seed/expected.local.json` ada,
`RealSeedAcceptanceTests` ikut jalan di `dotnet test backend/Planner.slnx`; kalau salah satu
tidak ada, test itu di-skip (begitu pula di CI).

## Menjalankan lokal (Docker)

Butuh Docker + Compose v2.

```bash
cp .env.example .env
# isi POSTGRES_PASSWORD (mis. `openssl rand -hex 24`); SEED_USER_EMAIL dan
# SEED_USER_PASSWORD (min. 10 karakter) hanya perlu kalau memakai seeder
docker compose up --build
```

Buka **https://localhost**. Sertifikatnya dari CA internal Caddy, jadi browser akan
memperingatkan; lanjutkan saja, atau percayai CA-nya dengan
`docker compose exec caddy caddy trust`.

Port 443 terpakai? Di `.env` isi `HTTPS_PORT=8443` dan `PUBLIC_ORIGIN=https://localhost:8443`.
`PUBLIC_ORIGIN` harus sama persis dengan alamat di browser; kalau tidak, semua POST ditolak
oleh pengecekan Origin di API.

Alur: `caddy (HTTPS) -> web (Next.js, :3000) -> api (:8080) -> postgres`. Hanya caddy yang
membuka port ke host (di `127.0.0.1`). Browser selalu memanggil `/api/*` di origin yang
sama; Next meneruskannya ke `http://api:8080`.

### Membuat akun

Buka **/daftar** (ada link dari halaman masuk), isi email, password (minimal 10 karakter),
dan nama (opsional). Akun langsung aktif dan langsung masuk; belum ada verifikasi email
maupun reset password lewat email (ganti password dari halaman Akun).

Akun baru otomatis mendapat:

- platform awal: **Gaji** (pemasukan), **Pemasukan lain** (pemasukan tambahan), **Kos**,
  **Biaya hidup**, dan **Pengeluaran lain** (pengeluaran rutin);
- kategori Daily Budget bawaan dan pengaturan default. Daily Budget otomatis tertaut ke
  "Biaya hidup" (pengeluaran) dan "Pemasukan lain" (pemasukan) saat pertama dipakai.

Perlindungan pendaftaran: maksimal 5 percobaan per IP per jam (`Auth__RegisterPerHour`),
paling banyak 4 proses daftar berjalan bersamaan, honeypot anti-bot, email unik (tanpa
membedakan huruf besar/kecil), dan pengecekan Origin seperti endpoint POST lain. Batas per IP
disimpan di memori, jadi ter-reset saat api restart.

Sesi login: cookie `HttpOnly` berisi token acak; server hanya menyimpan hash SHA-256-nya.
Sesi kedaluwarsa bila **tidak dipakai selama 30 hari** (`Auth__IdleTimeoutDays`), dicek di
server dari `last_seen_at`; sesi yang lewat batas ditolak (401), cookie dihapus, dan sesinya
dicabut. Selama app dibuka minimal sekali dalam 30 hari, tidak perlu login ulang: cookie
diperpanjang otomatis (paling sering sekali sehari). Sesi juga dicabut saat keluar, saat
"Keluar dari semua perangkat", saat perangkat dihapus di Pengaturan → Perangkat, saat ganti
password (semua perangkat lain), dan saat perintah `seed` dijalankan dengan reset password.

Perintah yang sering dipakai:

```bash
docker compose ps                  # status + health
docker compose logs -f api         # log JSON (Serilog)
docker compose down                # stop, data tetap ada di volume pgdata
docker compose down -v             # stop + HAPUS database lokal
```

### Seed data (opsional)

Akun tidak harus dibuat lewat seeder. Seeder dipakai untuk mengisi data contoh atau
restore backup. Setelah stack sehat, impor `seed/seed.json` (file lokal, lihat di atas; tanpa file itu, mulai
dari `seed/seed.example.json`). File tidak ada di image: folder `seed/` di-mount read-only
ke container. Idempotent; aman diulang:

```bash
docker compose --profile tools run --rm seed
```

Email dan password diambil dari `SEED_USER_EMAIL` / `SEED_USER_PASSWORD` di `.env`.
Password user yang sudah ada tidak ditimpa kecuali ditambah `--reset-password`:

```bash
docker compose --profile tools run --rm seed seed --file /app/seed/seed.json --reset-password
```

Restore dari backup JSON memakai perintah yang sama dengan `--file` ke file backup
(salin dulu ke container, atau mount foldernya).
Backup JSON ikut membawa penyesuaian saldo (`balance_adjustments`); file seed/backup lama
tanpa kunci itu tetap bisa diimpor.

### Tanpa Docker (pengembangan)

```bash
dotnet test backend/Planner.slnx                      # test integrasi butuh Docker (Testcontainers)
cd frontend && npm ci && npm run dev                  # API default di http://localhost:5080
npm run lint && npm run typecheck && npm test
```

## CI

`.github/workflows/ci.yml`:

| Kejadian | Hasil |
| --- | --- |
| pull request | lint workflow, test api, test web, build image (tidak di-push) |
| push ke `main` | sama, lalu push `ghcr.io/yosiaamado/planner-{api,web}:sha-<7 char>` |
| tag `v1.0.0` | sama, lalu push `:1.0.0` + `:sha-<7 char>` |

Tidak ada tag `latest` dan tidak ada deploy otomatis (hanya satu stack produksi, tanpa demo).
Deploy ke server dijalankan manual lewat workflow `release` (lihat "Rilis" di bawah).

## Deploy ke server (planner.dozlab.tech)

Planner adalah **satu stack pribadi** di `/srv/planner`, sama seperti `/srv/chatbot`
(bukan cetakan per klien). File siap salin ada di `deploy/srv/`; repo infra
(`E:\Business\infra`) sudah punya target `planner` (folder `planner/`, `up.sh`, `status.sh`,
`ci-deploy.sh`, `backup.sh`, `edge/sites/planner.caddy.example`).

### Persiapan (sekali)

1. **DNS**: A record `planner.dozlab.tech` ke IP VPS; cek `dig +short planner.dozlab.tech`.
2. **Repo infra** (di PC, lalu commit + push, di server `sudo git -C /srv pull --ff-only`):
   - `/srv/planner/docker-compose.yml`, `.env.example`, `.env.api.example`, `.env.web.example`
     dari `deploy/srv/` (di repo infra boleh ditaruh di folder `planner/`). `PLANNER_SUBNET`
     di `.env` (bawaan `172.29.250.0/24`) harus unik di server: cek dengan `docker network ls`
     dan `docker network inspect`. API hanya mempercayai `X-Real-IP` dari subnet itu.
   - Tambahkan target `planner` di `scripts/up.sh`, `status.sh`, `ci-deploy.sh` meniru `chatbot`
     (satu stack, `up.sh --tag <versi> planner`). Tanpa ini `up.sh` tidak mengenal `planner`.
   - Tambahkan database `planner` ke `scripts/backup.sh` (syarat backup harian di PRD).
3. **Database dan env** (di server):

   ```bash
   cd /srv/planner
   sudo cp .env.example .env && sudo cp .env.api.example .env.api && sudo cp .env.web.example .env.web
   DB_PASS="$(openssl rand -hex 24)"
   sudo /srv/scripts/provision-db.sh planner planner "$DB_PASS"
   sudo sed -i "s|__DB_PASSWORD__|$DB_PASS|" .env.api
   sudo chmod 600 .env.api && sudo chown "$USER": .env .env.api .env.web
   ```

4. **Caddy**: salin `deploy/srv/planner.caddy` ke `/srv/edge/sites/planner.caddy`, lalu
   `docker exec caddy caddy validate --config /etc/caddy/conf/Caddyfile` dan
   `docker exec caddy caddy reload --config /etc/caddy/conf/Caddyfile`.
5. **GHCR**: server sudah `docker login ghcr.io` (lihat README infra). Package
   `planner-api` dan `planner-web` muncul setelah CI pertama untuk tag rilis.

6. **Secret GitHub untuk rilis dari Actions** (repo planner → Settings → Secrets and
   variables → Actions): `DEPLOY_SSH_KEY`, `DEPLOY_KNOWN_HOSTS`, `DEPLOY_HOST`, `DEPLOY_USER`.
   Isinya sama dengan yang dipakai repo `cms` / `catalogue` (key yang di server dikunci ke
   `/srv/scripts/ci-deploy.sh`). Tanpa secret ini workflow `release` gagal di langkah ssh.

### Rilis

```bash
git tag v1.2.0 && git push origin v1.2.0     # tunggu CI hijau (image 1.2.0 muncul di GHCR)
```

Lalu di GitHub: repo planner → **Actions → release → Run workflow**, isi `tag`: `1.2.0`
(atau `sha-xxxxxxx` untuk satu commit `main`). Server menjalankan
`ci-deploy.sh deploy planner <tag> planner`; kalau container tidak sehat dalam 4 menit,
versi sebelumnya dipasang kembali dan job-nya merah.

Cara manual di server tetap bisa:

```bash
/srv/scripts/up.sh --tag 1.2.0 planner
/srv/scripts/status.sh --http
```

Migration database jalan otomatis saat api start (`Startup__RunMigrations=true`).

### Seed / restore di produksi (opsional)

Server boleh mulai kosong: buat akun lewat `/daftar`. Untuk memulihkan data dari
`seed.json` atau backup, image tidak membawa data; kirim `seed.json` dari PC lalu jalankan service `seed` (mount
`./seed` read-only), dan hapus filenya setelah selesai:

```bash
# di PC
scp seed/seed.json <user>@<server>:/srv/planner/seed/seed.json
# di server
cd /srv/planner && sudo chown 1654:1654 seed/seed.json && sudo chmod 600 seed/seed.json   # 1654 = user `app` di image api
SEED_USER_EMAIL='<email>' SEED_USER_PASSWORD='<min. 10 karakter>' \
  docker compose --profile tools run --rm seed
shred -u seed/seed.json
```

Jangan simpan password itu di `.env*`; ganti lewat aplikasi bila perlu.

### Rollback

```bash
/srv/scripts/up.sh --tag <versi lama> planner
```

Migration EF tidak punya jalur mundur otomatis: rilis yang mengubah skema (hapus/ubah
kolom) hanya aman di-rollback bila ada backup sebelum naik versi
(`/srv/scripts/backup.sh planner`).

## Konfigurasi API

| Variabel | Fungsi |
| --- | --- |
| `ConnectionStrings__Default` | koneksi PostgreSQL |
| `App__PublicOrigin` | **wajib**; origin browser, dipakai pengecekan Origin (API gagal start bila kosong) |
| `Auth__CookieName` / `Auth__CookieSecure` | nama dan atribut cookie sesi (`dp_session`, secure) |
| `Auth__IdleTimeoutDays` | sesi kedaluwarsa bila tidak dipakai selama sekian hari (default 30); cookie `Max-Age` ikut nilai ini |
| `Auth__RefreshAfterHours` | cookie diterbitkan ulang (diperpanjang) paling sering sekali per sekian jam (default 24) |
| `ReverseProxy__TrustedNetworks` | CIDR yang boleh mengirim `X-Real-IP` (hanya subnet network stack ini, dari `PLANNER_SUBNET`); selain itu IP peer dipakai |
| `Startup__RunMigrations` | jalankan migration saat start |
| `Auth__RegisterPerHour` | batas pendaftaran per IP per jam (default 5) |
| `SEED_USER_EMAIL` / `SEED_USER_PASSWORD` (min. 10 karakter) / `SEED_USER_NAME` | hanya untuk perintah `seed` |

Frontend: `API_INTERNAL_URL` (tujuan rewrite `/api/*`) **di-bake saat build image**
(`--build-arg`, default `http://api:8080`); `AUTH_COOKIE_NAME` dibaca saat runtime.
