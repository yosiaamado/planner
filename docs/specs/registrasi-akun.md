# Registrasi akun publik

## Repo context
- Backend .NET 10 di `backend/` (slnx `backend/Planner.slnx`). Lapisan: `Planner.Domain` (entitas, `ErrorCodes`), `Planner.Application` (service `IApplicationService`, validator FluentValidation, `DomainException`), `Planner.Infrastructure` (EF Core Postgres, seeding), `Planner.Api` (minimal API `IEndpointModule`, middleware). Test: `cd backend && dotnet test Planner.slnx` (integration pakai Testcontainers Postgres; Docker harus jalan). Baseline: 442 test hijau.
- Frontend Next.js 16 di `frontend/`: `npm run test` (vitest + MSW), `npm run typecheck`, `npm run lint`. Baseline: 281 test hijau.
- Pesan untuk user ditulis dalam Bahasa Indonesia. Data contoh di test harus fiktif.
- Origin/CSRF sudah global lewat `backend/src/Planner.Api/Http/OriginCheckMiddleware.cs` (semua POST tanpa Origin/Referer yang cocok → 403 `CSRF_REJECTED`). Tidak perlu kode baru, cukup test.
- Test integrasi: `ApiFactory.CreateClient()` memberi X-Real-IP unik per client, jadi limiter per IP tidak bocor antar test. `CreateRawClient()` tanpa header Origin.

## Requirement
Siapa pun bisa membuat akun di `/daftar` (link dari `/login`) dengan email + password (≥10 karakter) + nama opsional. Tanpa verifikasi email: akun langsung aktif dan langsung login (session cookie sama dengan login). Akun baru otomatis punya platform awal standar, kategori Daily Budget default, dan settings default. Seeder CLI tidak diubah.

- AC-1 `POST /api/auth/register` valid → 201, Set-Cookie session (atribut sama dengan login), body `{ user }`; cookie itu langsung bisa `GET /api/settings` → 200.
- AC-2 Akun baru punya 5 platform: Gaji (pemasukan, sort 1), Pemasukan lain (pemasukan_tambahan, 2), Kos (pengeluaran_rutin, 3), Biaya hidup (pengeluaran_rutin, 4), Pengeluaran lain (pengeluaran_rutin, 5); 8 kategori Daily Budget default (`DailyCategoryDefaults.Seed`); satu baris `user_settings` dengan nilai default (TanggalSaldoAwal = hari ini, BulanMulaiRencana = bulan ini, sisanya default entitas). Link Daily Budget dibiarkan null → auto-pick yang ada memilih "Biaya hidup" (expense) dan "Pemasukan lain" (income).
- AC-3 Email sudah terdaftar (case-insensitive, trim) → 409 `EMAIL_TAKEN`, tanpa info lain tentang akun itu.
- AC-4 Lebih dari 5 request register per IP per jam → 429 `REGISTER_RATE_LIMITED`.
- AC-5 Tanpa Origin → 403 `CSRF_REJECTED`.
- AC-6 Password < 10 karakter → 400 `VALIDATION_FAILED` dengan `errors.password`.
- AC-7 Honeypot `website` terisi → 400 `VALIDATION_FAILED` dengan pesan umum, tanpa membuat user, tanpa menyebut field `website`.
- AC-8 Halaman `/daftar` publik (proxy tidak redirect), mengikuti kartu login (AmbientGlow, ThemeToggle, kartu `rounded-3xl`), sukses → masuk ke `/`. `/login` punya link ke `/daftar` dan sebaliknya.

## Slices
- S1 Backend register — AC-1..AC-7 — BE
- S2 Frontend /daftar — AC-8 (+ tampilan error AC-3, AC-4, AC-6) — FE

## API contract
### POST /api/auth/register
- Auth: anonymous (`.AllowAnonymous()`). Origin check global berlaku.
- Request body (JSON camelCase):
  ```json
  { "email": "budi@contoh.test", "password": "minimal-sepuluh", "name": "Budi", "website": "" }
  ```
  Validasi (FluentValidation, 400 `VALIDATION_FAILED`, `errors.<field>`):
  - `email`: wajib ("Email wajib diisi."); setelah trim 3–254 karakter; format email valid ("Format email tidak valid.").
  - `password`: wajib; min 10 ("Password minimal 10 karakter."); max 128.
  - `name`: opsional; max 100 setelah trim. Kosong/whitespace → nama = bagian sebelum `@` dari email.
  - `website`: honeypot, TIDAK divalidasi oleh validator (supaya nama field tidak muncul di `errors`). Dicek di service: tidak kosong → `DomainException(ValidationFailed, "Pendaftaran tidak dapat diproses.")` tanpa `errors`.
- Response 201:
  ```json
  { "user": { "id": "0193…", "email": "budi@contoh.test", "name": "Budi" } }
  ```
  + `Set-Cookie` session (pakai `SessionCookie.Append`, sama dengan login). `email` disimpan trim (case asli), `EmailNormalized` = `AuthService.NormalizeEmail`.
- Errors:
  - 400 `VALIDATION_FAILED` — validasi / honeypot.
  - 403 `CSRF_REJECTED` — Origin/Referer tidak cocok.
  - 409 `EMAIL_TAKEN` — title "Email sudah terdaftar", detail "Email ini sudah terdaftar. Silakan masuk." (juga saat race: unique index `users.email_normalized` → tangkap `DbUpdateException` → 409).
  - 429 `REGISTER_RATE_LIMITED` — title "Terlalu banyak pendaftaran", detail "Terlalu banyak percobaan daftar dari jaringan ini. Coba lagi nanti.", extension `retryAfterSeconds` (dari `MetadataName.RetryAfter` lease bila ada, fallback 3600; concurrency reject → 1).

## File map
### Backend (S1, owner: be-register)
- `backend/src/Planner.Domain/Common/ErrorCodes.cs` — change — tambah `EmailTaken` (409) dan `RegisterRateLimited` (429) di `ErrorCodes` + `ErrorCatalog`.
- `backend/src/Planner.Application/Auth/AuthContracts.cs` — change — `RegisterRequest`.
- `backend/src/Planner.Application/Auth/AuthValidators.cs` — change — `RegisterRequestValidator` (pola `ChangePasswordRequestValidator`).
- `backend/src/Planner.Application/Auth/AccountProvisioner.cs` — create — membuat platform awal + settings default + kategori Daily untuk user baru (dalam `IUserContextOverride.RunAs(userId)`).
- `backend/src/Planner.Application/Daily/DailyCategoryDefaults.cs` — change kecil bila perlu (mis. memakai ulang `EnsureAsync` di dalam RunAs; jangan ubah perilaku lama).
- `backend/src/Planner.Application/Auth/AuthService.cs` — change — `RegisterAsync` (pola `LoginAsync`: hash argon2id lewat `IPasswordHasher`, buat `Session`, satu transaksi untuk user + provisioning + session).
- `backend/src/Planner.Api/Endpoints/AuthEndpoints.cs` — change — map `/register` (pola `/login`), `Results.Json(..., statusCode: 201)` atau `Results.Created`.
- `backend/src/Planner.Api/Program.cs` — change — rate limiter: `/api/auth/register` dapat ConcurrencyLimiter (PermitLimit 4, QueueLimit 0, partisi "register") **dan** FixedWindow per IP (kunci = `ClientIpResolver.Resolve`, `PermitLimit` = config `Auth:RegisterPerHour` default 5, window 1 jam, QueueLimit 0). Pakai `PartitionedRateLimiter.CreateChained`. `OnRejected` memilih kode sesuai path (login tetap `LOGIN_LOCKED`).
- `backend/tests/Planner.IntegrationTests/RegisterTests.cs` — create.

### Frontend (S2, owner: fe-register)
- `frontend/src/lib/api/auth.ts` — change — `useRegister()` (pola `useLogin`).
- `frontend/src/lib/api/errors.ts` — change bila perlu — pesan untuk `EMAIL_TAKEN`, `REGISTER_RATE_LIMITED` (pola `LOGIN_LOCKED`).
- `frontend/src/app/daftar/page.tsx`, `register-form.tsx`, `register.test.tsx` — create (pola `frontend/src/app/login/*`).
- `frontend/src/app/login/page.tsx` atau `login-form.tsx` — change — link "Belum punya akun? Daftar" → `/daftar`.
- `frontend/src/proxy.ts` — change — `/daftar` masuk `PUBLIC_PREFIXES` (+ test proxy bila sudah ada).
- `frontend/src/mocks/handlers/auth.ts` — change — handler `*/api/auth/register`.

## Interfaces
- [S1] `public sealed record RegisterRequest(string? Email, string? Password, string? Name, string? Website);`
- [S1] `AuthService.RegisterAsync(string email, string password, string? name, string? honeypot, string ip, string? userAgent, CancellationToken ct) : Task<LoginResult>`
- [S1] `AccountProvisioner.ProvisionAsync(Guid userId, CancellationToken ct) : Task` (dipanggil di dalam transaksi register).
- [S1↔S2] Response 201 `{ user: User }` (tipe `User` FE yang sama dengan login). Error body problem+json dengan `code` seperti di kontrak.
- [S2] `useRegister()` → mutation `{ email, password, name?, website }` → `{ user: User }`. MSW mock: email `terdaftar@example.com` → 409 `EMAIL_TAKEN`; email `spam@example.com` → 429 `REGISTER_RATE_LIMITED` (`retryAfterSeconds: 3600`); password < 10 → 400 `VALIDATION_FAILED` `errors.password`; selain itu 201 + set cookie mock `dp_session`.

## Tests
### Backend (`RegisterTests.cs`)
- [S1] Register_CreatesAccount_SetsCookie_AndSettingsIs200 — 201; cookie atribut sama dengan login (httponly, secure, samesite=lax, max-age=34560000); `GET /api/settings` dengan cookie itu → 200; `GET /api/auth/me` → email sama.
- [S1] Register_ProvisionsStarterPlatforms — `GET /api/platforms` berisi tepat 5 platform dengan nama/jenis/urutan di AC-2.
- [S1] Register_ProvisionsDailyDefaultsAndLinks — 8 kategori Daily default; link Daily (endpoint links/overview yang ada) → expense "Biaya hidup", income "Pemasukan lain".
- [S1] Register_PersistsSettingsRow — ada tepat 1 baris `user_settings` untuk user baru dengan `bulan_mulai_rencana` = bulan TestClock.
- [S1] Register_DuplicateEmail_CaseInsensitive_Returns409 — daftar `X@contoh.test`, lalu ` x@CONTOH.test ` → 409 `EMAIL_TAKEN`; body tidak memuat id/nama user lain; jumlah user dengan email itu tetap 1.
- [S1] Register_RateLimitedPerIp — 5 request dari IP sama (boleh gagal validasi) lolos limiter, ke-6 → 429 `REGISTER_RATE_LIMITED`; IP lain tetap bisa.
- [S1] Register_WithoutOrigin_Returns403 — `CreateRawClient()` → 403 `CSRF_REJECTED`, user tidak dibuat.
- [S1] Register_ShortPassword_Returns400 — password 9 karakter → 400, `errors.password` ada.
- [S1] Register_Honeypot_Returns400_NoUser — `website` terisi → 400 `VALIDATION_FAILED`, body tidak mengandung "website", user tidak dibuat.
- [S1] Register_PasswordHashedArgon2id — `users.password_hash` mulai `$argon2id$`; login dengan password itu → 200.
- [S1] Register_BlankName_DefaultsToEmailLocalPart.
### Frontend (`register.test.tsx`)
- [S2] submit valid → `useRegister` dipanggil, redirect `/`.
- [S2] tombol disabled sampai email & password terisi; hint "minimal 10 karakter" tampil.
- [S2] 409 → alert "sudah terdaftar" + link ke `/login`.
- [S2] 429 → alert rate limit.
- [S2] 400 → pesan di bawah field password.
- [S2] honeypot input ada, tersembunyi (`aria-hidden`, `tabIndex=-1`, `autoComplete="off"`) dan nilainya dikirim sebagai `website`.
- [S2] login page punya link ke `/daftar`; proxy tidak me-redirect `/daftar`.

## Review focus
- RF-1 [S1] Limiter register memakai IP dari `ClientIpResolver` (X-Real-IP hanya dari proxy tepercaya), bukan `RemoteIpAddress` mentah — kalau tidak, semua user di belakang Caddy berbagi satu bucket. → test: Register_RateLimitedPerIp (IP lain tetap lolos).
- RF-2 [S1] Partisi limiter login tidak berubah perilaku (concurrency 4, `LOGIN_LOCKED`), dan endpoint lain tetap tanpa limiter. → test: LoginConcurrencyTests yang sudah ada tetap hijau + Register_RateLimitedPerIp.
- RF-3 [S1] Race email duplikat (unique index) → 409, bukan 500. → test: Register_DuplicateEmail_CaseInsensitive_Returns409 (+ boleh test paralel 2 request email sama → satu 201, satu 409).
- RF-4 [S1] Provisioning gagal di tengah tidak meninggalkan user tanpa platform (satu transaksi). → test: Register_ProvisionsStarterPlatforms + review kode.
- RF-5 [S2] Autofill browser tidak mengisi honeypot (`autoComplete="off"`, nama tidak umum seperti `website` tapi label tersembunyi), dan pengguna screen reader tidak melihatnya. → test: honeypot input tersembunyi.

## Decisions & assumptions
- Product owner dilewati: semua keputusan bisnis sudah final dari user.
- Limiter per IP in-memory (FixedWindow 5/jam) — reset saat restart API; cukup untuk single instance di VPS. Semua request register dihitung (termasuk yang gagal) supaya enumerasi email lewat 409 juga dibatasi.
- Honeypot terisi → 400 umum (bukan sukses palsu), supaya manusia yang kena autofill tetap mendapat umpan balik.
- 409 memang mengungkap bahwa email terdaftar (keputusan user); dibatasi oleh limiter.
- User yang sudah login boleh membuka `/daftar`; register mengganti cookie dengan sesi akun baru.
