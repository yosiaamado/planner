# Penyesuaian Saldo ("Sesuaikan saldo sebelum gajian") — technical brief

Engineer tidak boleh mengedit file ini; laporkan celah ke main thread. File ini di-commit: **hanya angka fiktif** (contoh di bawah dikarang). Jangan salin angka dari `docs/specs/debt-planner.md` (gitignored, berisi data nyata) ke spec, test, atau mock.

Kontrak dasar (bentuk error, auth, Origin/CSRF, tipe bersama, aturan Calculation): `docs/specs/debt-planner.md` (lokal) dan `docs/specs/daily-budget.md`. Semua di bawah memperluas itu; tidak ada yang berubah kecuali disebut di sini.

## Repo context

- Monorepo `E:\Business\planner`: `backend/` .NET 10 (Planner.Domain / Application / Infrastructure (EF Core + Postgres) / Api minimal API, xUnit v3 + Testcontainers), `frontend/` Next.js 16 App Router + Tailwind 4 + TanStack Query + sonner + MSW + Vitest. Baca `frontend/AGENTS.md` sebelum kerja FE.
- Perintah BE: `dotnet build backend/Planner.slnx` · `dotnet test backend/Planner.slnx` (Docker untuk integrasi) · migrasi `dotnet ef migrations add BalanceAdjustments -p backend/src/Planner.Infrastructure -s backend/src/Planner.Api` · fixture `python backend/tools/expected_example.py --check` (harus tetap lolos).
- Perintah FE (dari `frontend/`): `npm run lint` · `npx tsc --noEmit` · `npm test` · `npm run build` · mock `NEXT_PUBLIC_API_MOCKS=1 npm run dev` (login `pengguna@example.com` / `password123`).
- Konvensi BE: modul endpoint `IEndpointModule` + `MapGroup`, `.WithValidation<T>()`; service `IApplicationService` (auto-register), validator FluentValidation (auto-scan); error `throw new DomainException(ErrorCodes.X, pesan, extensions?)` → ProblemDetails dengan `code` (katalog `Domain/Common/ErrorCodes.cs`); `NotFoundException` → 404 `NOT_FOUND`; validasi → 400 `VALIDATION_FAILED` + `errors{field:[pesan]}`. Entitas milik user: `IUserOwned` + `builder.BelongsToUser()` + `HasQueryFilter(e => e.UserId == CurrentUserId)` di `AppDbContext`. Uang = `long` Rupiah bulat; bulan = `YearMonth` (JSON `"2026-12"`); tanggal JSON `"2026-12-24"`; JSON camelCase.
- Konvensi FE: modul API `lib/api/<x>.ts` (tipe + fetcher + hook via `apiFetch`), `queryKeys` + `invalidateMoney` di `lib/api/query-keys.ts`, error `lib/api/errors.ts`, mock `src/mocks/handlers/*.ts` didaftarkan di `mocks/handlers/index.ts`, state mock `mocks/handlers/state.ts`, form `components/ui/field.tsx`, sheet `components/ui/sheet.tsx`, toast `sonner`, uang `formatRupiah` (`lib/format.ts`), bulan `lib/month.ts`.
- Clock test: `TestClock` = 2026-12; test mengatur hari sendiri.

## Requirement

Story: Sebagai pengguna, sebelum gajian saya ingin mencocokkan saldo yang tercatat dengan saldo nyata di rekening, supaya realisasi dan proyeksi memakai angka yang benar.

| AC | Pernyataan |
|---|---|
| AC-1 | Tombol "Sesuaikan saldo" ada di Dashboard dan di halaman Catat; membuka sheet berisi tanggal, saldo nyata, catatan (opsional). |
| AC-2 | Tanggal default = hari ini. (Keputusan user, 2026-12-02: sehari sebelum `tanggalBatasGaji` bila hari ini tepat H−1, hari ini bila H−1 masih di depan karena server menolak tanggal masa depan, dan hari ini bila H−1 sudah lewat — semuanya berarti hari ini.) |
| AC-3 | Sebelum simpan, UI menampilkan saldo tercatat pada tanggal itu dan selisih (nyata − tercatat). Tercatat = definisi yang sama persis dengan "saldo sekarang" Dashboard (saldo awal + transaksi s.d. dan termasuk tanggal itu), ditambah penyesuaian sebelumnya. |
| AC-4 | Simpan menyimpan penyesuaian sebesar selisih pada bulan anggaran tanggal tersebut (BudgetMonthRule). |
| AC-5 | Penyesuaian menggeser realisasi, saldo sekarang, dan proyeksi Summary, Dashboard, Simulasi melalui engine yang sama. Tidak pernah muncul sebagai tagihan. (Keputusan user, 2026-12-29: muncul juga di Rencana sebagai baris "Penyesuaian saldo" di atas Pemasukan. Mulai bulan penyesuaian, "Saldo utama" Rencana ditambatkan ke saldo proyeksi, jadi angka barisnya = saldo proyeksi − saldo menurut rencana, bukan `selisih` yang tersimpan. "Sisa" tidak berubah. Mode Rencana di Summary tetap rencana murni.) |
| AC-6 | Riwayat penyesuaian: daftar dan hapus. Setelah simpan, toast menawarkan "Urungkan" (= hapus). Hapus mengembalikan proyeksi persis seperti sebelumnya. |
| AC-7 | Dashboard menampilkan pengingat "Cek saldo sebelum gajian" dari 3 hari sebelum tanggal batas gaji sampai hari H (inklusif). |
| AC-8 | Penyesuaian ikut di backup/seed (round-trip; file lama tanpa kunci tetap bisa diimpor), export CSV/xlsx/Markdown, dan terisolasi per user. |

## Slices

- S1 Backend — AC-2 (hanya bulan anggaran), AC-3, AC-4, AC-5, AC-6 (API), AC-8 — BE
- S2 Frontend — AC-1, AC-2, AC-3 (UI), AC-6 (UI + Urungkan), AC-7, AC-8 (tombol unduh CSV) — FE

Strategi: **paralel (contract-first)**. FE membangun klien + UI terhadap mock MSW yang mengikuti contoh JSON di bawah.

## API contract

Semua endpoint: sesi cookie wajib (401 `UNAUTHENTICATED`), POST/DELETE melewati cek Origin/CSRF yang sudah ada (403 `CSRF_REJECTED`). Data selalu dibatasi user saat ini lewat global query filter; id milik user lain = 404.

Kode error baru (tambah ke `ErrorCodes` + `ErrorCatalog`):

| Code | Status | Title |
|---|---|---|
| `BALANCE_ADJUSTMENT_OUT_OF_ORDER` | 409 | "Sudah ada penyesuaian yang lebih baru" |
| `BALANCE_ADJUSTMENT_BEFORE_START` | 422 | "Tanggal sebelum tanggal saldo awal" |

Aturan validasi tanggal (dipakai preview **dan** create, urutan dicek seperti ini):
1. wajib, format `yyyy-MM-dd`, dalam `TransactionRules` (2000-01-01 … 2100-12-31) → 400 `VALIDATION_FAILED` `errors.tanggal`.
2. `tanggal > today` → 400 `VALIDATION_FAILED` `errors.tanggal = ["Tanggal tidak boleh di masa depan."]`.
3. `tanggal <= settings.TanggalSaldoAwal` → 422 `BALANCE_ADJUSTMENT_BEFORE_START`, extensions `{ "tanggalSaldoAwal": "2026-11-30" }`.
4. `tanggal < MAX(tanggal penyesuaian yang ada)` → 409 `BALANCE_ADJUSTMENT_OUT_OF_ORDER`, extensions `{ "tanggalTerakhir": "2026-12-24" }`. Tanggal **sama** dengan yang terakhir diizinkan.

### GET /api/balance-adjustments/preview?tanggal=2026-12-24&saldoNyata=11550000
- `tanggal` wajib; `saldoNyata` opsional (long, −1.000.000.000.000 … 1.000.000.000.000).
- Tanpa efek samping. Menghitung `saldoTercatat` = `RecordedBalanceCalculator.AtAsync(tanggal)`.
- 200:
```json
{ "tanggal": "2026-12-24", "bulanAnggaran": "2026-12", "saldoTercatat": 11800000, "saldoNyata": 11550000, "selisih": -250000, "tanggalTerakhir": null }
```
  Tanpa `saldoNyata` → `"saldoNyata": null, "selisih": null`. `tanggalTerakhir` = tanggal penyesuaian terbaru milik user atau `null`.
- Error: aturan tanggal 1–4; `saldoNyata` di luar batas → 400 `errors.saldoNyata`.

### POST /api/balance-adjustments
- Body: `{ "tanggal": "2026-12-24", "saldoNyata": 11550000, "catatan": "Cek ATM" }`
  - `tanggal`: aturan 1–4. `saldoNyata`: wajib, long, −1.000.000.000.000 … 1.000.000.000.000 (boleh 0 dan negatif). `catatan`: opsional, ≤ 200 karakter, di-trim, kosong → `null`.
- Server menghitung `saldoTercatat`, `selisih = saldoNyata − saldoTercatat` (boleh 0 = "sudah dicek, cocok"), `bulanAnggaran = BudgetMonthRule.ForBalanceAdjustment(tanggal, settings.TanggalBatasGaji)`.
- 201, header `Location: /api/balance-adjustments/{id}`, body = `BalanceAdjustment`:
```json
{ "id": "0193a6c2-0000-7000-8000-000000000001", "tanggal": "2026-12-24", "bulanAnggaran": "2026-12", "saldoNyata": 11550000, "saldoTercatat": 11800000, "selisih": -250000, "catatan": "Cek ATM", "createdAt": "2026-12-24T09:00:00+07:00", "tercatatSaatIni": 11800000, "perluDitinjau": false }
```
- Errors: 400 `VALIDATION_FAILED` (`errors.tanggal|saldoNyata|catatan`), 409 `BALANCE_ADJUSTMENT_OUT_OF_ORDER`, 422 `BALANCE_ADJUSTMENT_BEFORE_START`. Contoh:
```json
{ "type": "about:blank", "title": "Sudah ada penyesuaian yang lebih baru", "status": 409, "code": "BALANCE_ADJUSTMENT_OUT_OF_ORDER", "detail": "Hapus penyesuaian tanggal 24 Des 2026 dulu untuk menyesuaikan tanggal sebelumnya.", "tanggalTerakhir": "2026-12-24" }
```

### GET /api/balance-adjustments
- 200: array (tidak dipaginasi; volume kecil) urut `tanggal` desc, lalu `createdAt` desc, lalu `id` desc. Item = bentuk `BalanceAdjustment` di atas. `[]` jika kosong.
- `tercatatSaatIni` / `perluDitinjau`: lihat algoritma di Interfaces.

### DELETE /api/balance-adjustments/{id:guid}
- 204. Tidak ada / milik user lain → 404 `NOT_FOUND`. Dipakai juga oleh "Urungkan". Hapus tidak dibatasi urutan.

### GET /api/export/balance-adjustments.csv?from=2026-01&to=2026-12
- `from`/`to` opsional, parse via `ExportQuery.ParseRange` (filter `bulanAnggaran`). 200 `text/csv; charset=utf-8` dengan BOM, nama `penyesuaian-saldo-<ExportText.DateStamp(today)>.csv`, CRLF.
- Header persis: `tanggal,bulan_anggaran,saldo_nyata,saldo_tercatat,selisih,catatan`. Contoh baris: `2026-12-24,2026-12,11550000,11800000,-250000,Cek ATM`. Urut `tanggal`, `createdAt`, `id` naik.

### Perubahan kontrak yang sudah ada
- `GET /api/dashboard` — tambah 2 field di akhir: `"tanggalBatasGaji": 25`, `"penyesuaianTerakhir": "2026-12-24" | null` (tanggal penyesuaian terbaru). `saldoSekarang`, `bulanIni.realisasi.sisa`, `proyeksi[]`, `peringatan`, `tabunganAman` kini memperhitungkan penyesuaian.
- `GET /api/summary` — tiap `rows[]` tambah `"penyesuaian": -250000` (0 jika tidak ada). `sisa` = masuk − keluar + penyesuaian; `saldo` ikut bergeser. `masuk`/`keluar`/`byJenis`/per-platform tidak berubah.
- `GET /api/export/backup.json` — tambah array `balance_adjustments` (lihat Data).
- `GET /api/export/workbook.xlsx` — sheet baru "Penyesuaian Saldo". `GET /api/export/ai-context.md` — section baru "## Penyesuaian Saldo".

### Data
Tabel `balance_adjustments` (migrasi `BalanceAdjustments`):

| Kolom | Tipe | Catatan |
|---|---|---|
| id | uuid PK | `Guid.CreateVersion7()`, `ValueGeneratedNever` |
| user_id | uuid not null | FK users, via `BelongsToUser()`; global query filter |
| tanggal | date not null | |
| saldo_nyata | bigint not null | |
| saldo_tercatat | bigint not null | snapshot saat dibuat |
| selisih | bigint not null | check `ck_balance_adjustments_selisih`: `selisih = saldo_nyata - saldo_tercatat` |
| bulan_anggaran | date not null | `YearMonthConverter`, check first-day (`ConfigurationExtensions.FirstDayCheck`) |
| catatan | varchar(200) null | |
| created_at | timestamptz not null | |

Index `ix_balance_adjustments_user_id_tanggal` (user_id, tanggal). Tidak ada FK ke platform. Data lama: tidak ada baris → semua angka eksisting identik. Rollback: `Down` drop tabel (kehilangan penyesuaian saja).

Seed/backup (`snake_case`), kunci top-level opsional `balance_adjustments`:
```json
"balance_adjustments": [
  { "id": "0193a6c2-0000-7000-8000-000000000001", "tanggal": "2026-12-24", "bulan_anggaran": "2026-12", "saldo_nyata": 11550000, "saldo_tercatat": 11800000, "selisih": -250000, "catatan": "Cek ATM", "created_at": "2026-12-24T02:00:00+00:00" }
]
```
Impor: upsert per `id` dengan pola transaksi (id asing milik user lain → id baru); `bulan_anggaran` kosong → `ForBalanceAdjustment`; `created_at` kosong → `clock.Now`; `selisih != saldo_nyata − saldo_tercatat` → `SeedException`; tanggal di luar `TransactionRules` → `SeedException`. Snapshot **tidak** dihitung ulang dan aturan urutan **tidak** diterapkan (ini restore). Kunci hilang/null → dilewati. `seed/seed.example.json` ditambah `"balance_adjustments": []` (dokumentasi skema; angka fixture tidak berubah).

## File map

### Backend
- [S1] `backend/src/Planner.Domain/Entities/BalanceAdjustment.cs` — create — entitas `IUserOwned` (follow pattern at: `backend/src/Planner.Domain/Entities/BillAdjustment.cs:5`)
- [S1] `backend/src/Planner.Domain/Calculation/CashflowInput.cs` — change — record `BalanceAdjustmentAmount` + param opsional terakhir `BalanceAdjustments` (follow pattern at: `CashflowInput.cs:7` `MonthAmount`)
- [S1] `backend/src/Planner.Domain/Calculation/CashflowResult.cs` — change — `MonthResult` tambah `long Penyesuaian = 0` di akhir
- [S1] `backend/src/Planner.Domain/Calculation/CashflowEngine.cs` — change — Realisasi/Proyeksi: `penyesuaian[i]` = Σ nominal bulan itu; `sisa = masuk − keluar + penyesuaian`; `running += sisa`; Rencana: 0 (follow pattern at: `CashflowEngine.cs:120-123`, `:150-162`)
- [S1] `backend/src/Planner.Domain/Common/ErrorCodes.cs` — change — 2 kode baru (follow pattern at: `ErrorCodes.cs:5-33`, katalog `:40-70`)
- [S1] `backend/src/Planner.Application/Transactions/BudgetMonthRule.cs` — change — `ForBalanceAdjustment` (follow pattern at: `BudgetMonthRule.cs:8`)
- [S1] `backend/src/Planner.Application/Calculation/RecordedBalanceCalculator.cs` — create — hasil ekstraksi `CurrentCashAsync` + penyesuaian (follow pattern at: `backend/src/Planner.Application/Dashboard/DashboardService.cs:63-74`)
- [S1] `backend/src/Planner.Application/Calculation/CashflowInputLoader.cs` — change — muat `BalanceAdjustments` dengan filter `BulanAnggaran >= start`, group per bulan (follow pattern at: `CashflowInputLoader.cs:36-40`)
- [S1] `backend/src/Planner.Application/Dashboard/DashboardService.cs` + `DashboardContracts.cs` — change — pakai `RecordedBalanceCalculator.AtAsync(today)` (hapus `CurrentCashAsync`); tambah `TanggalBatasGaji`, `PenyesuaianTerakhir` di akhir `DashboardResponse` (`DashboardContracts.cs:26`)
- [S1] `backend/src/Planner.Application/Summary/SummaryContracts.cs` — change — `MonthRowDto` tambah `long Penyesuaian` (diisi di `MonthRowDto.From`, dipanggil `SummaryService.cs:26`)
- [S1] `backend/src/Planner.Application/Simulation/ScenarioRunner.cs` / `Planner.Domain/Simulation/ScenarioCalculator.cs` — verify/change — pastikan input skenario dibuat dengan `with` dari baseline loader sehingga `BalanceAdjustments` terbawa (`ScenarioRunner.cs:26`, `ScenarioCalculator.cs:107`)
- [S1] `backend/src/Planner.Application/BalanceAdjustments/BalanceAdjustmentContracts.cs` — create — DTO + request + validator + rules (follow pattern at: `backend/src/Planner.Application/Transactions/TransactionContracts.cs:7-54`)
- [S1] `backend/src/Planner.Application/BalanceAdjustments/BalanceAdjustmentService.cs` — create — list/preview/create/delete (follow pattern at: `TransactionService.cs:69`, `:132`)
- [S1] `IAppDbContext` (folder `backend/src/Planner.Application/Abstractions/`) — change — `DbSet<BalanceAdjustment> BalanceAdjustments`
- [S1] `backend/src/Planner.Infrastructure/Persistence/AppDbContext.cs` — change — DbSet + query filter (follow pattern at: `AppDbContext.cs:28`, `:72`)
- [S1] `backend/src/Planner.Infrastructure/Persistence/Configurations/BudgetConfigurations.cs` — change — `BalanceAdjustmentConfiguration` (follow pattern at: `BudgetConfigurations.cs:90-107`)
- [S1] `backend/src/Planner.Infrastructure/Persistence/Migrations/<ts>_BalanceAdjustments.cs` — create — via `dotnet ef`
- [S1] `backend/src/Planner.Api/Endpoints/BalanceAdjustmentEndpoints.cs` — create — group `/api/balance-adjustments`, tag "BalanceAdjustments" (follow pattern at: `backend/src/Planner.Api/Endpoints/TransactionEndpoints.cs:11-39`)
- [S1] `backend/src/Planner.Api/Endpoints/ExportEndpoints.cs` — change — `GET /balance-adjustments.csv` (follow pattern at: `ExportEndpoints.cs:12-18`)
- [S1] `backend/src/Planner.Infrastructure/Export/CsvExporter.cs` — change — `ExportBalanceAdjustmentsAsync` (follow pattern at: `CsvExporter.cs:14-46`)
- [S1] `backend/src/Planner.Infrastructure/Export/WorkbookExporter.cs` — change — sheet "Penyesuaian Saldo": Tanggal, Bulan anggaran, Saldo nyata, Saldo tercatat, Selisih, Catatan; uang pakai `Money(...)` (follow pattern at: `WorkbookExporter.cs:23-24`, `:115-125`)
- [S1] `backend/src/Planner.Application/Export/AiMarkdownExporter.cs` — change — `AppendBalanceAdjustmentsAsync` setelah Transaksi, rentang `window.TxFrom..TxTo` per `bulanAnggaran`; baris `- <tanggal Indonesia> · nyata Rp… · tercatat Rp… · selisih Rp… · <catatan>`; kosong → `_Belum ada penyesuaian._`; tambah 1 kalimat di header instruksi AI: "Saldo dan Sisa sudah termasuk penyesuaian saldo." (follow pattern at: `AiMarkdownExporter.cs:53`, `:232`)
- [S1] `backend/src/Planner.Infrastructure/Export/BackupExporter.cs` — change — `BackupBalanceAdjustment` + field `BalanceAdjustments` di `BackupDocument` (follow pattern at: `BackupExporter.cs:31-32`, `:117-129`)
- [S1] `backend/src/Planner.Infrastructure/Seeding/SeedDocument.cs` — change — `List<SeedBalanceAdjustment>? BalanceAdjustments = null` di akhir + record (follow pattern at: `SeedDocument.cs:6-18`, `:77-85`)
- [S1] `backend/src/Planner.Infrastructure/Seeding/SeedImporter.cs` — change — `UpsertBalanceAdjustmentsAsync` dipanggil setelah `UpsertTransactionsAsync` (follow pattern at: `SeedImporter.cs:63`, `:535-580`)
- [S1] `seed/seed.example.json` — change — `"balance_adjustments": []`
- [S1] `backend/tests/Planner.Domain.Tests/BalanceAdjustmentEngineTests.cs` — create
- [S1] `backend/tests/Planner.IntegrationTests/BalanceAdjustmentTests.cs` — create (follow pattern at: `TransactionTests.cs`, `UserScopingTests.cs`)
- [S1] `backend/tests/Planner.IntegrationTests/ExportTests.cs`, `SeedImportTests.cs` — change — test export/seed di bawah

### Frontend
- [S2] `frontend/src/lib/api/balance-adjustments.ts` — create — tipe + fetcher + hook (follow pattern at: `frontend/src/lib/api/transactions.ts:32-60`)
- [S2] `frontend/src/lib/api/query-keys.ts` — change — `balanceAdjustments`, `balanceAdjustmentPreview`; tambah `"balance-adjustments"` ke daftar `invalidateMoney` (follow pattern at: `query-keys.ts:6-28`)
- [S2] `frontend/src/lib/api/dashboard.ts` — change — `Dashboard` tambah `tanggalBatasGaji: number; penyesuaianTerakhir: DateStr | null`
- [S2] `frontend/src/lib/api/summary.ts` — change — `MonthRow` tambah `penyesuaian: number` (tampilan Summary tidak wajib berubah)
- [S2] `frontend/src/lib/api/export.ts` — change — `balanceAdjustmentsCsvUrl(from?, to?)` (follow pattern `csvUrl`)
- [S2] `frontend/src/lib/balance-check.ts` + `balance-check.test.ts` — create — fungsi murni tanggal default & jendela pengingat (follow pattern at: `frontend/src/lib/budget-month.ts:4`)
- [S2] `frontend/src/components/balance/balance-adjust-sheet.tsx` — create — sheet form + preview + toast Urungkan (follow pattern at: `components/transactions/transaction-form-sheet.tsx`, toast di `components/dashboard/mark-paid-sheet.tsx`)
- [S2] `frontend/src/components/balance/balance-check-reminder.tsx` — create — kartu/banner pengingat di Dashboard
- [S2] `frontend/src/components/balance/balance-adjustment-history.tsx` — create — daftar + hapus (konfirmasi) + badge "Perlu ditinjau"
- [S2] `frontend/src/components/balance/*.test.tsx` — create — test komponen di bawah
- [S2] `frontend/src/components/dashboard/dashboard-view.tsx` — change — tombol "Sesuaikan saldo" di `PageHeader.actions` + `<BalanceCheckReminder>` di atas grid + `<BalanceAdjustSheet>` (follow pattern at: `dashboard-view.tsx:45-49`, `:70-75`)
- [S2] `frontend/src/components/transactions/transaction-list.tsx` — change — tombol sekunder "Sesuaikan saldo" di samping "Catat" (follow pattern at: `transaction-list.tsx:116-124`)
- [S2] `frontend/src/app/(app)/catat/page.tsx` — change — render `<BalanceAdjustmentHistory />` setelah `TransactionList`
- [S2] `frontend/src/components/export/export-view.tsx` — change — link "Unduh CSV penyesuaian saldo" memakai from/to yang sama (follow pattern at: `export-view.tsx:161`)
- [S2] `frontend/src/mocks/handlers/balance-adjustments.ts` — create; `mocks/handlers/index.ts`, `state.ts`, fixture dashboard — change — state `balanceAdjustments: []`, dashboard mock `tanggalBatasGaji: 25`, `penyesuaianTerakhir: null`; preview mock: `saldoTercatat = 11_800_000` + Σ selisih state dengan tanggal ≤ query, `bulanAnggaran` = hari ≥ 25 → bulan+1 (follow pattern at: `mocks/handlers/transactions.ts:1-30`)

## Interfaces

### Backend
- [S1] `Planner.Domain.Entities.BalanceAdjustment : IUserOwned` — `Guid Id = Guid.CreateVersion7()`, `Guid UserId`, `DateOnly Tanggal`, `long SaldoNyata`, `long SaldoTercatat`, `long Selisih`, `YearMonth BulanAnggaran`, `string? Catatan`, `DateTimeOffset CreatedAt`.
- [S1] `public sealed record BalanceAdjustmentAmount(YearMonth Month, long Nominal);`
- [S1] `CashflowInput(..., IReadOnlySet<(Guid PlatformId, YearMonth Month)> PaidAdjustments, IReadOnlyList<BalanceAdjustmentAmount>? BalanceAdjustments = null)` — `null` = tidak ada; call site lama tetap kompilasi.
- [S1] `MonthResult(..., IReadOnlyDictionary<Guid, long> ByPlatform, long Penyesuaian = 0)` — invarian: `Sisa == Masuk − Keluar + Penyesuaian`, `Saldo[i] == Saldo[i−1] + Sisa[i]`. Mode Rencana: `Penyesuaian == 0`. Penyesuaian dengan bulan < `StartMonth` diabaikan.
- [S1] `BudgetMonthRule.ForBalanceAdjustment(DateOnly tanggal, int tanggalBatasGaji) : YearMonth` — `tanggal.Day >= tanggalBatasGaji ? bulan+1 : bulan` (siklus gaji; setara `Default(tanggal, Jenis.Pemasukan, batas)`).
- [S1] `RecordedBalanceCalculator(IAppDbContext db, IAppClock clock) : IApplicationService`
  - `Task<long> AtAsync(DateOnly asOf, CancellationToken ct)` = `settings.SaldoAwal + Σ±transaksi (TanggalSaldoAwal < tanggal ≤ asOf) + Σ selisih penyesuaian (TanggalSaldoAwal < tanggal ≤ asOf)`; tanda transaksi = `+` jika `Jenis.IsIncome()` else `−`; tanpa settings → cutoff `clock.Today`, saldo awal 0 (sama dengan perilaku sekarang). **Satu-satunya** rumus saldo tercatat; Dashboard memakai `AtAsync(clock.Today)`.
- [S1] `BalanceAdjustmentContracts.cs`:
  - `record BalanceAdjustmentDto(Guid Id, DateOnly Tanggal, YearMonth BulanAnggaran, long SaldoNyata, long SaldoTercatat, long Selisih, string? Catatan, DateTimeOffset CreatedAt, long TercatatSaatIni, bool PerluDitinjau)`
  - `record CreateBalanceAdjustmentRequest(DateOnly? Tanggal, long? SaldoNyata, string? Catatan)` + `CreateBalanceAdjustmentRequestValidator` (aturan tanggal 1, saldoNyata wajib & |x| ≤ `TransactionRules.MaxNominal`, catatan ≤ 200)
  - `record BalanceAdjustmentPreviewDto(DateOnly Tanggal, YearMonth BulanAnggaran, long SaldoTercatat, long? SaldoNyata, long? Selisih, DateOnly? TanggalTerakhir)`
- [S1] `BalanceAdjustmentService(IAppDbContext db, IAppClock clock, RecordedBalanceCalculator balance) : IApplicationService`
  - `Task<IReadOnlyList<BalanceAdjustmentDto>> ListAsync(CancellationToken ct)`
  - `Task<BalanceAdjustmentPreviewDto> PreviewAsync(DateOnly? tanggal, long? saldoNyata, CancellationToken ct)`
  - `Task<BalanceAdjustmentDto> CreateAsync(CreateBalanceAdjustmentRequest request, CancellationToken ct)`
  - `Task DeleteAsync(Guid id, CancellationToken ct)` (404 via `NotFoundException`)
  - Algoritma `TercatatSaatIni` (List, satu query transaksi per tanggal + satu query penyesuaian, hitung di memori): untuk penyesuaian A = `SaldoAwal + Σ±transaksi (cutoff, A.Tanggal] + Σ selisih penyesuaian B dengan B.Tanggal ≤ A.Tanggal dan (B.CreatedAt, B.Id) < (A.CreatedAt, A.Id)`. `PerluDitinjau = TercatatSaatIni != SaldoTercatat`. Untuk respons Create, `TercatatSaatIni = SaldoTercatat`, `PerluDitinjau = false`.
- [S1] `DashboardResponse(..., DashboardTabunganAman TabunganAman, int TanggalBatasGaji, DateOnly? PenyesuaianTerakhir)`
- [S1] `MonthRowDto(..., SelisihDto? SelisihRealisasiRencana, long Penyesuaian)`
- [S1] `CsvExporter.ExportBalanceAdjustmentsAsync(YearMonth? from, YearMonth? to, CancellationToken ct) : Task<ExportFile>`
- [S1] `SeedBalanceAdjustment(string? Id, string? Tanggal, string? BulanAnggaran, long SaldoNyata, long SaldoTercatat, long Selisih, string? Catatan, string? CreatedAt)`; `SeedDocument(..., List<SeedBalanceAdjustment>? BalanceAdjustments = null)`. `SeedReport` tidak berubah.

### Frontend
- [S2] `lib/api/balance-adjustments.ts`:
```ts
export type BalanceAdjustment = { id: string; tanggal: DateStr; bulanAnggaran: Month; saldoNyata: number; saldoTercatat: number; selisih: number; catatan: string | null; createdAt: string; tercatatSaatIni: number; perluDitinjau: boolean };
export type BalanceAdjustmentPreview = { tanggal: DateStr; bulanAnggaran: Month; saldoTercatat: number; saldoNyata: number | null; selisih: number | null; tanggalTerakhir: DateStr | null };
export type BalanceAdjustmentInput = { tanggal: DateStr; saldoNyata: number; catatan?: string | null };
export function useBalanceAdjustments(): UseQueryResult<BalanceAdjustment[]>;            // key ["balance-adjustments"]
export function useBalanceAdjustmentPreview(tanggal: DateStr | null): UseQueryResult<BalanceAdjustmentPreview>; // key ["balance-adjustments","preview",tanggal]; enabled bila tanggal != null; tanpa saldoNyata
export function useCreateBalanceAdjustment(): UseMutationResult<BalanceAdjustment, ApiError, BalanceAdjustmentInput>; // onSuccess invalidateMoney
export function useDeleteBalanceAdjustment(): UseMutationResult<void, ApiError, string>;  // onSuccess invalidateMoney
```
- [S2] `lib/balance-check.ts`:
  - (dihapus) `defaultAdjustmentDate` — default tanggal kini langsung `dashboard.today` (lihat AC-2).
  - `balanceCheckWindow(today: DateStr, tanggalBatasGaji: number): { start: DateStr; end: DateStr } | null` — kandidat H = tanggal batas di bulan `today` dan di bulan berikutnya (batas 1–28, selalu valid); kembalikan jendela pertama dengan `H−3 ≤ today ≤ H` (`start = H−3`, `end = H`), selain itu `null`.
  - `shouldRemindBalanceCheck(today: DateStr, tanggalBatasGaji: number, penyesuaianTerakhir: DateStr | null): boolean` — jendela ≠ null dan (`penyesuaianTerakhir` null atau `< start`).
  - Sumber kebenaran: `today` dan `tanggalBatasGaji` dari `GET /api/dashboard` (jam server); bulan anggaran dari preview server. FE tidak menghitung bulan anggaran.
- [S2] `BalanceAdjustSheet` props `{ open: boolean; onOpenChange: (open: boolean) => void }` — baca `useDashboard()` untuk default tanggal; field Tanggal, Saldo nyata (`nominal-input`, boleh negatif tidak wajib di UI — minimal ≥ 0 di input, server tetap menerima negatif), Catatan. Panel preview: "Tercatat" = `preview.saldoTercatat`, "Selisih" = `saldoNyata − saldoTercatat` (hitung lokal saat mengetik; server menghitung ulang saat simpan), keterangan: < 0 "Ada pengeluaran yang belum dicatat", > 0 "Ada pemasukan yang belum dicatat", = 0 "Saldo sudah cocok"; "Masuk bulan anggaran <Bulan>" dari `preview.bulanAnggaran`. Error preview/create 409/422 ditampilkan inline di field tanggal memakai `detail`. Sukses: tutup sheet, `toast.success("Saldo disesuaikan", { action: { label: "Urungkan", onClick: delete(id) }, duration: 10000 })`; urungkan sukses → `toast("Penyesuaian dibatalkan")`.
- [S2] `BalanceCheckReminder` props `{ d: Dashboard; onAdjust: () => void }` — render `null` bila `!shouldRemindBalanceCheck(d.today, d.tanggalBatasGaji, d.penyesuaianTerakhir)`; selain itu kartu "Cek saldo sebelum gajian" + tombol "Sesuaikan saldo" → `onAdjust`.
- [S2] `BalanceAdjustmentHistory` (tanpa props) — `useBalanceAdjustments()`; sembunyi jika kosong; tiap item: tanggal, bulan anggaran, nyata, tercatat, selisih, catatan, badge "Perlu ditinjau" bila `perluDitinjau` (teks bantu: "Transaksi sebelum tanggal ini berubah. Hapus lalu sesuaikan ulang."), tombol hapus (`IconButton`, `aria-label="Hapus penyesuaian <tanggal>"`) dengan konfirmasi.

## Tests

Data fiktif bersama (integrasi): user baru; settings `saldoAwal 5_000_000`, `tanggalSaldoAwal 2026-11-30`, `bulanMulaiRencana 2026-11`, `tanggalBatasGaji 25`; platform "Gaji" (pemasukan), "Biaya hidup" (pengeluaran_rutin); transaksi: Gaji 8_000_000 @2026-12-01, Biaya hidup 1_200_000 @2026-12-10, Biaya hidup 300_000 @2026-12-26; clock 2026-12-27. → tercatat @2026-12-24 = 11_800_000; saldo sekarang = 11_500_000.

### Backend — Domain (`BalanceAdjustmentEngineTests`)
- [S1] `Realisasi_AdjustmentShiftsSisaAndSaldoFromItsMonth` — input start 2026-10, saldoAwal 10_000_000, adjustment (2026-11, −250_000): Okt `Saldo` = baseline; Nov `Penyesuaian` −250_000, `Sisa` = baseline −250_000, `Masuk`/`Keluar` = baseline; tiap bulan ≥ Nov `Saldo` = baseline −250_000.
- [S1] `Proyeksi_ShiftsEveryLaterMonthByExactlySelisih` — sama di mode Proyeksi, termasuk bulan sesudah `CurrentMonth`.
- [S1] `Rencana_IgnoresAdjustments` — mode Rencana: semua `Saldo` dan `Sisa` = baseline, `Penyesuaian` = 0.
- [S1] `AdjustmentBeforeStartMonth_IsIgnored` — adjustment (2026-09) dengan start 2026-10 → hasil = baseline.
- [S1] `BudgetMonthRule_ForBalanceAdjustment` (theory): (2026-12-24, 25) → 2026-12; (2026-12-25, 25) → 2027-01; (2026-12-31, 25) → 2027-01; (2026-12-01, 1) → 2027-01; (2026-11-30, 28) → 2026-12.

### Backend — Integrasi (`BalanceAdjustmentTests`)
- [S1] `Preview_ReturnsTercatatSelisihAndBudgetMonth` — `?tanggal=2026-12-24&saldoNyata=11550000` → 200 `saldoTercatat 11800000`, `selisih -250000`, `bulanAnggaran "2026-12"`, `tanggalTerakhir null`; tanpa `saldoNyata` → `selisih null`.
- [S1] `Preview_TercatatEqualsDashboardSaldoSekarangForToday` — preview `tanggal=2026-12-27` `saldoTercatat` == dashboard `saldoSekarang` == 11_500_000.
- [S1] `Create_StoresSnapshotAndFixedSelisih` — 201, `Location` berisi id, body `saldoTercatat 11800000`, `selisih -250000`, `catatan "Cek ATM"`; baris DB sama.
- [S1] `Create_ShiftsSaldoSekarangByExactlySelisih` — dashboard `saldoSekarang` 11_500_000 → 11_250_000.
- [S1] `Create_ShiftsSummaryDashboardAndSimulasiProjectionByExactlySelisih` — untuk Summary mode proyeksi & realisasi, Dashboard `proyeksi[]`, dan baseline Simulasi: setiap bulan ≥ 2026-12 `saldo_after − saldo_before == -250000`; bulan 2026-11 tidak berubah; Summary `rows[2026-12].penyesuaian == -250000`; Summary mode rencana identik sebelum/sesudah.
- [S1] `Create_BudgetMonthAroundBatasGaji` — create @2026-12-24 → `bulanAnggaran "2026-12"`; lalu create @2026-12-25 → `"2027-01"`.
- [S1] `Create_SecondAdjustmentSameDate_IncludesFirstInTercatat` — setelah −250_000 @2026-12-24, preview tanggal sama + `saldoNyata 11550000` → `saldoTercatat 11550000`, `selisih 0`; create sukses (201).
- [S1] `Create_BeforeLatestAdjustment_Returns409` — ada @2026-12-24, create @2026-12-20 → 409 `BALANCE_ADJUSTMENT_OUT_OF_ORDER`, `tanggalTerakhir "2026-12-24"`.
- [S1] `Create_OnTanggalSaldoAwal_Returns422` — @2026-11-30 → 422 `BALANCE_ADJUSTMENT_BEFORE_START`.
- [S1] `Create_FutureDate_Returns400` — @2026-12-28 → 400 `errors.tanggal`.
- [S1] `Create_InvalidBody_Returns400` — `saldoNyata` null → `errors.saldoNyata`; `saldoNyata 1000000000001` → `errors.saldoNyata`; catatan 201 karakter → `errors.catatan`.
- [S1] `Create_ZeroSelisih_IsAllowed` — `saldoNyata 11800000` @2026-12-24 → 201 `selisih 0`, dashboard `penyesuaianTerakhir "2026-12-24"`.
- [S1] `Delete_RestoresProjectionAndSaldoSekarang` — setelah create lalu DELETE (204): dashboard `saldoSekarang` == 11_500_000 dan seluruh `proyeksi[]` + Summary proyeksi `rows[].saldo` identik dengan sebelum create.
- [S1] `List_BackdatedTransaction_FlagsPerluDitinjau` — setelah create, tambah Biaya hidup 100_000 @2026-12-15 → item `tercatatSaatIni 11700000`, `perluDitinjau true`, `selisih -250000` (tetap).
- [S1] `List_OrderedNewestFirst` — 2 item (@12-24, @12-26) → urutan [12-26, 12-24].
- [S1] `UserB_CannotListOrDeleteUserA_Adjustment` — B: GET list `[]`; DELETE id A → 404; dashboard B `saldoSekarang`/`penyesuaianTerakhir` tidak terpengaruh; A: list masih 1 item.
- [S1] `Delete_Unknown_Returns404`.
- [S1] `Post_WithoutOrigin_Returns403` — mengikuti pola `CsrfTests`.

### Backend — Export & seed
- [S1] `BalanceAdjustmentsCsv_HeaderAndRow` (`ExportTests`) — baris 1 `tanggal,bulan_anggaran,saldo_nyata,saldo_tercatat,selisih,catatan`, baris 2 `2026-12-24,2026-12,11550000,11800000,-250000,Cek ATM`; `from=2027-01` → hanya header.
- [S1] `Workbook_HasPenyesuaianSaldoSheet` — sheet "Penyesuaian Saldo" ada, baris 2 kolom Selisih = −250000.
- [S1] `AiMarkdown_IncludesPenyesuaianSaldoSection` — berisi `## Penyesuaian Saldo` dan teks Rupiah untuk 250.000 serta "Cek ATM"; user tanpa data → `_Belum ada penyesuaian._`.
- [S1] `Backup_RoundTrip_PreservesBalanceAdjustments` (`SeedImportTests`) — backup.json memiliki `balance_adjustments[0]` dengan `selisih -250000`, `saldo_tercatat 11800000`, `bulan_anggaran "2026-12"`; impor ke user baru → list sama (tanggal, saldoNyata, saldoTercatat, selisih, bulanAnggaran, catatan) dan dashboard `saldoSekarang` sama.
- [S1] `SeedImport_WithoutBalanceAdjustmentsKey_Succeeds` — JSON tanpa kunci → impor sukses, list `[]`; `seed/seed.example.json` tetap diimpor dan `expected_example.py --check` lolos.
- [S1] `SeedImport_SelisihMismatch_Fails` — `saldo_nyata 100, saldo_tercatat 40, selisih 50` → `SeedException`.

### Frontend
- [S2] `BalanceAdjustSheet defaults to today` (balance-adjust-sheet.test.tsx) — dashboard today 2026-12-10 → Tanggal "10 Des 2026"; today 2026-12-24 → "24 Des 2026".
- [S2] `shouldRemindBalanceCheck window` — batas 25, terakhir null: 2026-12-21 false, 2026-12-22 true, 2026-12-25 true, 2026-12-26 false; batas 2: 2026-11-28 false, 2026-11-29 true (H = 2026-12-02), 2026-12-02 true, 2026-12-03 false; batas 25, today 2026-12-24: terakhir 2026-12-22 → false, terakhir 2026-12-21 → true.
- [S2] `BalanceAdjustSheet opens with default date` — mock dashboard today 2026-12-10, batas 25 → input tanggal bernilai 2026-12-24.
- [S2] `BalanceAdjustSheet shows preview` — mock preview tercatat 11_800_000; ketik 11.550.000 → tampil `formatRupiah(11800000)`, `formatRupiah(-250000)`, "Ada pengeluaran yang belum dicatat", "Desember 2026"; ketik 11.800.000 → "Saldo sudah cocok".
- [S2] `BalanceAdjustSheet saves and undoes` — simpan → POST body `{ tanggal: "2026-12-24", saldoNyata: 11550000 }`, toast "Saldo disesuaikan" dengan aksi "Urungkan"; klik → DELETE `/api/balance-adjustments/<id>` terkirim, toast "Penyesuaian dibatalkan", query `dashboard` dan `balance-adjustments` di-invalidate.
- [S2] `BalanceAdjustSheet shows 409 inline` — mock POST 409 → pesan `detail` tampil, sheet tetap terbuka.
- [S2] `BalanceCheckReminder visibility` — today 2026-12-22 batas 25 terakhir null → "Cek saldo sebelum gajian" tampil, tombol membuka sheet; today 2026-12-21 → tidak ada; terakhir 2026-12-22 → tidak ada.
- [S2] `Catat page has Sesuaikan saldo button` — tombol ada dan membuka sheet.
- [S2] `BalanceAdjustmentHistory lists and deletes` — 2 item mock, satu `perluDitinjau` → badge "Perlu ditinjau" muncul sekali; hapus + konfirmasi → DELETE terkirim, item hilang setelah refetch.
- [S2] `Export CSV penyesuaian link` — `href` = `/api/export/balance-adjustments.csv` (+ `?from=…&to=…` saat diisi).

## Review focus

- RF-1 [S1] Transaksi yang di-backdate / diedit sebelum tanggal penyesuaian (selisih tetap → bisa dobel hitung) harus terlihat sebagai `perluDitinjau` → test: `List_BackdatedTransaction_FlagsPerluDitinjau`
- RF-2 [S1] Agregat (saldo sekarang, loader engine, preview, `penyesuaianTerakhir`) wajib ikut filter per-user, bukan hanya endpoint list/delete → test: `UserB_CannotListOrDeleteUserA_Adjustment`
- RF-3 [S1] File backup/seed lama tanpa `balance_adjustments` tetap bisa diimpor dan fixture contoh tidak berubah → test: `SeedImport_WithoutBalanceAdjustmentsKey_Succeeds`
- RF-4 [S1] Mode Rencana (grid Rencana, sheet Rencana workbook, Summary rencana) tidak boleh tergeser penyesuaian → test: `Rencana_IgnoresAdjustments`
- RF-5 [S2] Jendela pengingat yang melintasi pergantian bulan (batas 1–3, H di bulan berikutnya) → test: `shouldRemindBalanceCheck window` (kasus batas 2, 2026-11-29)

## Decisions & assumptions

- **Model data**: tabel khusus `balance_adjustments` (keputusan user) — tidak pernah jadi tagihan, tidak ada di Rencana/platform, tidak masuk Daily Budget maupun Riwayat (legacy).
- **Selisih tetap saat dibuat** (snapshot), tidak dihitung ulang. Alasan: penyesuaian adalah pernyataan "pada tanggal X saldo saya Y"; selisih tetap membuat engine cukup menjumlah delta, hapus mengembalikan angka persis, dan audit jelas. Konsekuensi: transaksi yang belakangan dicatat sebelum tanggal penyesuaian bisa dihitung dua kali → ditandai `perluDitinjau` di riwayat; user menghapus lalu menyesuaikan ulang. Tidak ada koreksi otomatis.
- **Interaksi beberapa penyesuaian**: tercatat menyertakan semua penyesuaian dengan tanggal ≤ tanggal baru (termasuk tanggal sama), jadi tidak dobel hitung. Membuat penyesuaian dengan tanggal **sebelum** penyesuaian terbaru ditolak (409) karena akan menggeser saldo pada tanggal penyesuaian yang lebih baru yang sudah "dikunci" user. Tanggal sama diizinkan. Hapus bebas urutan; menghapus penyesuaian lama membuat yang lebih baru `perluDitinjau`.
- **Bulan anggaran**: siklus gaji — tanggal ≥ batas gaji masuk bulan berikutnya (`ForBalanceAdjustment`, setara `BudgetMonthRule.Default(tanggal, Pemasukan, batas)`). Default tanggal (hari ini) mengikuti aturan yang sama. Server satu-satunya penentu; FE membaca dari preview.
- **Engine**: penyesuaian masuk `CashflowInput` sekali di `CashflowInputLoader` (dipakai Dashboard, Summary, Plans, Simulasi, Workbook). Realisasi & Proyeksi: `Sisa` termasuk penyesuaian, `Masuk`/`Keluar` tidak. Rencana: diabaikan. Di bulan berjalan mode Proyeksi tetap memakai `max(rencana, realisasi)` per platform lalu menambah penyesuaian — bisa konservatif (pengeluaran tak tercatat mungkin sudah tercakup rencana); diterima karena user meminta pergeseran tepat sebesar selisih.
- **Saldo tercatat**: satu rumus (`RecordedBalanceCalculator`) untuk Dashboard dan preview/create. Penyesuaian dengan `bulanAnggaran < bulanMulaiRencana` tetap memengaruhi saldo sekarang tetapi tidak engine — sama dengan perilaku transaksi.
- **Validasi**: tanggal > tanggal saldo awal dan ≤ hari ini (penyesuaian pada tanggal saldo awal = ubah saldo awal di Pengaturan); `saldoNyata` |x| ≤ 1.000.000.000.000 (selaras `TransactionRules.MaxNominal`), boleh 0/negatif; catatan ≤ 200 (selaras keterangan transaksi). Selisih 0 diizinkan (menandai "sudah dicek" dan menyembunyikan pengingat).
- **Pengingat**: dihitung di FE (`lib/balance-check.ts`) dari `today` + `tanggalBatasGaji` + `penyesuaianTerakhir` yang dikirim `GET /api/dashboard` — jam dan pengaturan tetap bersumber dari server, tanpa endpoint tambahan. Pengingat hilang setelah ada penyesuaian bertanggal ≥ awal jendela. Batas gaji 1–28 (validasi Settings), jadi tidak perlu clamp akhir bulan.
- **Preview** = endpoint GET terpisah (tanpa side effect, tanpa CSRF). FE meminta preview per tanggal; selisih saat mengetik dihitung lokal (pengurangan saja), angka final dari respons POST.
- **CSV** = file terpisah `balance-adjustments.csv` (tidak dicampur ke `transactions.csv` karena nominal transaksi selalu positif dan kolomnya berbeda).
- **Summary UI**: field `penyesuaian` tersedia di `MonthRow`; menampilkannya di tabel Summary bukan bagian slice ini (follow-up bila diinginkan).
- **Konkurensi**: dua create bersamaan bisa lolos cek urutan; diterima (aplikasi satu user per akun).
- Asumsi: list tanpa paginasi (puluhan baris per tahun). Format respons error mengikuti writer ProblemDetails yang ada (`code` + extensions di root).
