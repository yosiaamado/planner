# Realisasi rencana (centang), Tabungan & Status rencana

Size: Large · Spec language: English with Indonesian domain terms. All user-facing copy below is final Bahasa Indonesia.

## Repo context
- Backend .NET 10 clean arch `backend/src/Planner.{Api,Application,Domain,Infrastructure}`. EF Core + Npgsql, snake_case columns, enums stored/serialised snake_case (`EnumSnakeCaseConverter`; JSON e.g. `"belum_bayar"`). Global per-user query filter for every `IUserOwned` entity; `builder.BelongsToUser()` in configs. Money = integer Rupiah `long`. Months = `YearMonth` (JSON `"2026-12"`, DB `date` first-of-month + `ConfigurationExtensions.FirstDayCheck`). Dates JSON `"yyyy-MM-dd"`.
- Errors: `throw new DomainException(ErrorCodes.X, "<detail id-ID>", extensions?)` → problem+json `{type,title,status,detail,instance,code,traceId,...extensions}`; status/title from `ErrorCatalog` (`Planner.Domain/Common`, file containing `class ErrorCodes`). Field errors: `QueryParsing.Invalid(field, msg)` / FluentValidation (`.WithValidation<T>()`) → 400 `VALIDATION_FAILED` with `errors: {field: [msg]}`. `NotFoundException` → 404 `NOT_FOUND`.
- Month bounds: `MonthBoundsGuard.BeginAsync(ct)).Month(field, m).ThrowIfInvalid()` for every incoming `bulan`.
- Pattern feature (table+config+service+endpoints+tests): `Domain/Entities/BalanceAdjustment.cs`, `Application/BalanceAdjustments/*`, `Api/Endpoints/BalanceAdjustmentEndpoints.cs`, config `Infrastructure/Persistence/Configurations/BudgetConfigurations.cs:109`, migration `Migrations/20261202020507_BalanceAdjustments.cs`, tests `tests/Planner.IntegrationTests/BalanceAdjustmentTests.cs`, `tests/Planner.Domain.Tests/BalanceAdjustmentEngineTests.cs`.
- Transactions: `Application/Transactions/TransactionService.cs:69` (create: `platform.EnsureActive()`, bounds, DB tx, `autoStatus.ReevaluateForPlatformAsync(platformId)` before commit). Delete at `:132` same pattern.
- Engine `Domain/Calculation/CashflowEngine.cs`; input loader `Application/Calculation/CashflowInputLoader.cs`; recorded saldo `Application/Calculation/RecordedBalanceCalculator.cs`. Grid `Application/Plans/PlanService.cs:19` (`GridAsync`), summary rows `:203`.
- Commands: backend `cd backend && dotnet test` (integration = PostgresFixture, `TestClock`). Migration: `dotnet ef migrations add RealisasiTabungan -p src/Planner.Infrastructure -s src/Planner.Api`. Frontend `cd frontend && npm test && npm run typecheck && npm run lint` (vitest + MSW in `frontend/src/mocks/handlers/*`, fixtures `frontend/src/mocks/fixtures*.ts`). FE API hooks `frontend/src/lib/api/*.ts` (TanStack Query, `apiFetch`, `invalidateMoney`), query keys `lib/api/query-keys.ts`. UI kit `components/ui/*` (Sheet, MoneyField, DatePicker, MonthPicker, Select, Combobox, Card, Badge; chart-kit `gauge.tsx`, `donut.tsx`). No native `<select>`/date inputs (`src/no-native-controls.test.ts`).

## Requirement
- AC-1 Every non-Daily Rencana row (all 4 jenis + Tabungan row) has a checkbox per month ≤ current month. Checking records realisation of the **remaining** amount (rencana − realisasi of that platform+month): creates a transaction (Tanggal per rule, BulanAnggaran = cell month, Keterangan `Realisasi rencana`) or, when realisasi ≥ rencana, only records the check.
- AC-2 Unchecking deletes the check and its auto-created transaction/savings entry (if it still exists). Deleting the auto transaction/entry elsewhere removes the check (no dangling check).
- AC-3 Checked cells count as paid in Proyeksi (same role as `tandai_lunas`).
- AC-4 Rencana cells for months ≤ current show realisasi amount + status chip (expense: Belum/Sebagian/Lunas/Lebih; income: Belum/Sebagian/Diterima/Lebih; Tabungan: Belum/Sebagian/Disetor/Lebih) + checkbox. Manually entered transactions are reflected. Grid footer adds rows Realisasi (sisa realisasi) and Selisih, plus Saldo utama / Tabungan / Total aset.
- AC-5 Daily-linked rows (expense & income) are never checkable.
- AC-6 Tabungan ledger: setor/tarik entries with running balance; tarik can't exceed balance (`SAVINGS_INSUFFICIENT`). New page `/tabungan` (nav) with list, add setor/tarik sheet, delete.
- AC-7 Planned monthly deposit "Tabungan" row in Rencana, editable per month, checkable (creates setor for remaining; uncheck deletes it).
- AC-8 Engine: savings excluded from main saldo (setor −saldo, tarik +saldo); per-month `tabungan` and `totalAset`; modes Rencana=plan, Realisasi=ledger, Proyeksi=plan/actual rule. With no savings, outputs identical to today. Settings `saldoAwalTabungan` (default 0).
- AC-9 Dashboard/Summary/Rencana footer show saldo utama, tabungan, total aset separately. "Tabungan aman" relabelled "Ruang aman" in UI (API names unchanged).
- AC-10 Dashboard card "Status rencana": 5-level ring gauge for the current month (levels/thresholds below) + overdue list.
- AC-11 AI Markdown export and backup.json include savings.

## Slices
- S1 Core: plan checks + cell status + savings ledger/plan + engine + settings — AC-1..AC-8 (BE). Backend.
- S2 Dashboard status rencana + dashboard savings + exports — AC-9 (dashboard), AC-10, AC-11. Backend. Depends on S1.
- S3 Rencana grid UI: status, checkbox, Tabungan row, footer — AC-1, AC-2, AC-4, AC-5, AC-7, AC-9 (Rencana footer). Frontend.
- S4 Tabungan page + nav + dashboard gauge/savings + Summary columns + settings field + "Ruang aman" relabel — AC-6, AC-9, AC-10. Frontend. Depends on S3 (query keys).
Order: [S1 ∥ S3] then [S2 ∥ S4].

## API contract
All endpoints: authenticated session cookie (existing auth), user-scoped via query filter; another user's ids → 404. JSON camelCase; enums snake_case.

### Shared DTO: `PlanCellStatus`
```json
{ "rencana": 1500000, "realisasi": 500000, "sisa": 1000000, "lebih": 0,
  "status": "sebagian", "checked": false, "ditandaiLunas": false, "checkable": true,
  "check": null }
```
- `status`: `belum | sebagian | lunas | lebih | tanpa_rencana` (rencana 0 & realisasi > 0 → `tanpa_rencana`). Entry omitted when rencana = 0, realisasi = 0, not checked.
- `checked`: a `plan_checks` row exists. `ditandaiLunas`: a `bill_adjustments` `tandai_lunas` row exists (platform rows only). Status is evaluated with `manualLunas = checked || ditandaiLunas` (checked ⇒ at least `lunas`; realisasi > rencana still `lebih` because `BillStatusCalculator` returns Lunas for manual — keep that: manual ⇒ `lunas`, `lebih` = excess amount field still filled).
- `checkable` (checkbox enabled): check window open (expenses/instalments/savings: any month; income: month ≤ current, or next month from payday) AND row not daily-linked AND platform active AND not `ditandaiLunas` AND (`checked` OR rencana > 0).
- `check`: `null` when unchecked; else `{ "autoId": "0193…" | null, "autoNominal": 1000000 | null }` — id + current nominal of the auto transaction (platform rows) or auto savings entry (Tabungan row); null when the check created nothing.
- Realisasi for platform rows = Σ transactions.nominal where platform_id & bulan_anggaran match. For the Tabungan row = Σ `setor` entries with that bulan_anggaran (tarik ignored).

### GET /api/plans/grid?from&to (changed)
Existing response plus:
```json
{
  "months": ["2026-11","2026-12","2027-01"],
  "groups": [{ "jenis": "cicilan_utang", "platforms": [{
      "platformId": "…", "name": "Kredivo", "isActive": true, "total": 3000000, "dailyLink": null,
      "cells": { "2026-12": { "nominal": 1500000, "manualNominal": 0, "loanNominal": 1500000, "loanIds": ["…"], "locked": true } },
      "status": { "2026-12": { "rencana": 1500000, "realisasi": 1500000, "sisa": 0, "lebih": 0, "status": "lunas",
                               "checked": true, "ditandaiLunas": false, "checkable": true,
                               "check": { "autoId": "…", "autoNominal": 1500000 } } } }] }],
  "tabungan": {
    "total": 2000000,
    "cells": { "2026-12": { "nominal": 1000000 }, "2027-01": { "nominal": 1000000 } },
    "status": { "2026-12": { "rencana": 1000000, "realisasi": 0, "sisa": 1000000, "lebih": 0, "status": "belum",
                             "checked": false, "ditandaiLunas": false, "checkable": true, "check": null } }
  },
  "summary": [{ "bulan": "2026-12", "masuk": 9000000, "keluar": 6000000, "sisa": 3000000, "saldo": 12000000,
    "tabunganAmanKumulatif": 8000000, "expectedTabungan": 0, "tabunganSesuaiTarget": 0, "sisaCicilanKeDepan": 0,
    "status": "aman", "byJenis": {…}, "selisihRealisasiRencana": { "masuk": 0, "keluar": -1000000, "sisa": 1000000 },
    "realisasiSisa": 4000000, "mutasiTabungan": 1000000, "tabungan": 1000000, "totalAset": 13000000 }]
}
```
- `status` map only contains months in [from,to] that are ≤ current month (empty `{}` otherwise; always present).
- Summary rows (Rencana mode): new `realisasiSisa` (Realisasi-mode `sisa`; null for months > current or before plan start), `mutasiTabungan` (net to savings, + = setor), `tabungan` (savings balance end of month), `totalAset` (= saldo + tabungan). All null in `Empty` rows.

### POST /api/plans/checks
- Body `{ "platformId": "uuid", "bulan": "2026-12" }`. Validation: both required (400 `VALIDATION_FAILED`, "Platform wajib diisi." / "Bulan wajib diisi."); bulan within MonthBounds.
- Effect (one DB transaction): sisa = rencana − realisasi. If sisa > 0 → insert transaction `{tanggal: PlanCheckDate.For(...), bulanAnggaran: bulan, platformId, nominal: sisa, keterangan: "Realisasi rencana", dailyCategoryId: null}` then `ReevaluateForPlatformAsync(platformId)`. Insert `plan_checks` with `transaction_id` (null when sisa ≤ 0).
- 201 → `PlanCellStatus` of that cell after the change.
- Errors:
  | status | code | when | detail |
  |---|---|---|---|
  | 404 | NOT_FOUND | platform not found / other user | "Data tidak ditemukan." |
  | 409 | PLATFORM_DAILY_LINKED | platform is daily expense or income platform | "Baris Daily Budget tidak bisa dicentang. Catat lewat Daily Budget." |
  | 422 | PLATFORM_ARCHIVED | platform inactive | (existing `EnsureActive` message) |
  | 422 | ADJUSTMENT_FUTURE_MONTH | income rows only: bulan > current month, except next month once today ≥ payday (`TanggalBatasGaji`; gaji rows: own due day first). Expenses, instalments and savings can be checked for any month; months ahead are dated today | "Bulan yang belum berjalan tidak bisa dicentang." |
  | 422 | NO_PLAN (new) | rencana = 0 | "Tidak ada rencana di bulan ini." |
  | 409 | ADJUSTMENT_EXISTS | `tandai_lunas` exists for platform+bulan | "Tagihan ini sudah ditandai lunas." |
  | 409 | PLAN_ALREADY_CHECKED (new) | check exists (incl. unique-index race → map `DbUpdateException` 23505) | "Rencana ini sudah dicentang." |

### DELETE /api/plans/checks?platformId={uuid}&bulan={yyyy-MM}
- 204. Deletes the check; if `transaction_id` not null and the transaction exists → delete it and `ReevaluateForPlatformAsync`. Missing/invalid params → 400 `VALIDATION_FAILED` (fields `platformId`, `bulan`). No check → 404.

### GET /api/savings
```json
{ "saldoAwal": 1000000, "saldo": 2500000,
  "entries": [
    { "id": "…", "tanggal": "2026-12-10", "bulanAnggaran": "2026-12", "tipe": "tarik", "nominal": 500000,
      "keterangan": "Servis motor", "saldoSetelah": 2500000, "dariRencana": false, "createdAt": "2026-12-10T09:15:00+07:00" },
    { "id": "…", "tanggal": "2026-12-01", "bulanAnggaran": "2026-12", "tipe": "setor", "nominal": 2000000,
      "keterangan": "Setoran rencana", "saldoSetelah": 3000000, "dariRencana": true, "createdAt": "…" } ] }
```
- Order of running balance: ascending (`tanggal`, `createdAt`, `id`) from `saldoAwal`; response list is the reverse (newest first). `saldo` = saldoAwal + Σsetor − Σtarik (all entries). `dariRencana` = referenced by a plan check. No pagination.

### POST /api/savings/entries
- Body `{ "tanggal": "2026-12-10", "tipe": "setor"|"tarik", "nominal": 500000, "keterangan": "…"?, "bulanAnggaran": "2026-12"? }`.
- Validation (400 `VALIDATION_FAILED`): tanggal required "Tanggal wajib diisi.", within `TransactionRules.InRange` "Tanggal di luar rentang yang diizinkan.", not after today "Tanggal tidak boleh di masa depan."; tipe required "Jenis wajib dipilih."; nominal required, 1..`PlanRules.MaxNominal` "Nominal harus antara 1 dan 1.000.000.000.000."; keterangan ≤ 200, no hidden chars (`TextSafety.ContainsHidden`) "Keterangan maksimal 200 karakter." / "Keterangan berisi karakter tak terlihat."; bulanAnggaran default = calendar month of tanggal, MonthBounds-checked.
- Tarik: 422 `SAVINGS_INSUFFICIENT` (new) when nominal > `maksTarik` where maksTarik = min running balance over all positions at or after the new entry's position (position = after all entries with (tanggal, createdAt) ≤ (new tanggal, now)). Detail `"Saldo tabungan tidak cukup. Maksimal penarikan pada tanggal ini Rp{n}."`, extension `saldoTersedia: max(0, maksTarik)`.
- 201 → entry DTO (same shape as list item; `saldoSetelah` computed).

### DELETE /api/savings/entries/{id}
- 204. Deletes the entry; a plan check referencing it is removed by FK cascade. If removing makes any later running balance < 0 → 409 `SAVINGS_BALANCE_NEGATIVE` (new) detail `"Tidak bisa dihapus: saldo tabungan akan minus pada {d MMM yyyy}."`, extension `tanggal: "yyyy-MM-dd"` (first negative point). 404 if missing.

### PUT /api/savings/plan
- Body `{ "bulan": "2027-01", "nominal": 1000000 }`; bulan required + MonthBounds; nominal 0..`PlanRules.MaxNominal` ("Nominal harus antara 0 dan 1.000.000.000.000."). nominal 0 deletes the row. Any month (future allowed). 200 → `{ "bulan": "2027-01", "nominal": 1000000 }`.

### POST /api/savings/plan/fill
- Body/validation/response identical to `POST /api/plans/fill` minus `platformId`: `{ "from", "to", "nominal", "onlyEmpty" }` → `{ "updated": 12, "skipped": 0 }` (pattern `PlanService.FillAsync`, max 36 months).

### POST /api/savings/plan-checks · DELETE /api/savings/plan-checks?bulan={yyyy-MM}
- POST body `{ "bulan": "2026-12" }`. Same errors as plan checks minus platform ones (NO_PLAN when no savings plan, PLAN_ALREADY_CHECKED). Effect: sisa = plan − Σsetor(bulan); if > 0 create entry `{tipe: setor, nominal: sisa, tanggal: PlanCheckDate.For(bulan, today, null), bulanAnggaran: bulan, keterangan: "Setoran rencana"}`; insert check with `platform_id = null`, `savings_entry_id`. 201 → `PlanCellStatus` of the Tabungan cell.
- DELETE: 204; deletes check + linked entry; if that makes balance negative → 409 `SAVINGS_BALANCE_NEGATIVE` and nothing is deleted. 404 if no check.

### GET/PUT /api/settings (changed)
- `SettingsDto` + `saldoAwalTabungan: number` (default 0). `UpdateSettingsRequest` + optional `saldoAwalTabungan` (omitted/null keeps current; 0..`PlanRules.MaxNominal`, "Saldo awal tabungan harus antara 0 dan 1.000.000.000.000."). Lowering it so the running balance goes < 0 → 409 `SAVINGS_BALANCE_NEGATIVE` detail `"Saldo awal tabungan terlalu kecil: saldo tabungan akan minus pada {d MMM yyyy}."`.

### GET /api/summary (changed, S1)
- Each `MonthRowDto` gains `mutasiTabungan`, `tabungan`, `totalAset` (numbers, per mode).

### GET /api/dashboard (changed, S2)
Existing fields unchanged (`saldoSekarang` now = saldo utama, excludes savings — via S1 RecordedBalanceCalculator) plus:
```json
"tabungan": { "saldoUtama": 4250000, "saldoTabungan": 2500000, "totalAset": 6750000,
              "rencanaBulanIni": 1000000, "setorBulanIni": 0 },
"statusRencana": {
  "level": "waspada", "levelDasar": "on_track", "persen": -2.5,
  "selisih": -250000, "asetProyeksi": 9750000, "asetRencana": 10000000,
  "saldoProyeksi": 7250000, "keluarRencana": 10000000,
  "terlambat": [ { "platformId": "…", "name": "Kredivo", "jenis": "cicilan_utang", "jatuhTempo": "2026-12-05",
                   "rencana": 1200000, "realisasi": 0, "sisa": 1200000, "status": "belum" } ],
  "totalTerlambat": 1200000 }
```
- `level`/`levelDasar`: `sangat_on_track | on_track | waspada | melenceng | keluar_jalur`. `statusRencana` is `null` when current month < bulan_mulai_rencana. `terlambat` sorted by `jatuhTempo` asc then name.

## Data
Migration `RealisasiTabungan` (one migration, S1):
| table | columns | constraints / indexes |
|---|---|---|
| `savings_entries` | `id uuid pk`, `user_id uuid`, `tanggal date`, `bulan_anggaran date`, `tipe varchar(10)` (`setor`/`tarik`, enum `SavingsTipe` via snake_case converter), `nominal bigint`, `keterangan varchar(200) null`, `created_at timestamptz` | ck `nominal > 0`; ck first-day `bulan_anggaran`; ix `(user_id, tanggal)`; FK user cascade (`BelongsToUser`) |
| `savings_plans` | `id uuid pk`, `user_id`, `bulan date`, `nominal bigint`, `created_at`, `updated_at` | ck `nominal > 0`; ck first-day; unique `(user_id, bulan)` |
| `plan_checks` | `id uuid pk`, `user_id`, `platform_id uuid null` (null = Tabungan row), `bulan date`, `transaction_id uuid null`, `savings_entry_id uuid null`, `created_at` | unique `(user_id, platform_id, bulan)` **NULLS NOT DISTINCT** (`.AreNullsDistinct(false)`); ck `(platform_id IS NOT NULL AND savings_entry_id IS NULL) OR (platform_id IS NULL AND transaction_id IS NULL)`; ck first-day; FK `platform_id`→platforms ON DELETE CASCADE; FK `transaction_id`→transactions **ON DELETE CASCADE**; FK `savings_entry_id`→savings_entries **ON DELETE CASCADE**; ix on `transaction_id`, `savings_entry_id` |
| `user_settings` | + `saldo_awal_tabungan bigint not null default 0` | ck `>= 0` |
- Existing data: no backfill. Existing users → 0 savings, no checks; engine output identical (test RF-3). Existing `bill_adjustments` `tandai_lunas` untouched and keep working (still in Proyeksi paid set; grid shows `ditandaiLunas: true`, checkbox checked+disabled).
- Seed import (`Infrastructure/Seeding/SeedImporter.cs`): no new data. If it has a "reset/replace user data" path that deletes transactions/platforms, cascades cover `plan_checks`; S1 must also delete `savings_entries`/`savings_plans` there if it wipes per-user tables explicitly (verify; otherwise no change).
- Rollback: `Down` drops the 3 tables and the column (savings data lost — acceptable, feature-scoped).

### Engine algorithm (S1, `CashflowEngine.Compute`)
New input: `SaldoAwalTabungan`, `SavingsPlans` (month → planned setor ≥ 0), `SavingsActuals` (month → Setor, Tarik), `SavingsPaid` (months whose Tabungan cell is checked).
```
mutasi(month):                       // net flow main → savings
  Rencana:   plan[m]
  Realisasi: setor[m] - tarik[m]
  Proyeksi:  m < current  → setor[m] - tarik[m]
             m == current → (SavingsPaid ∋ m ? setor[m] : max(setor[m], plan[m])) - tarik[m]
             m > current  → plan[m]
loop i: running += masuk - keluar + penyesuaian - mutasi[i]; saldo[i] = running
        tab += mutasi[i]   (tab starts at SaldoAwalTabungan); tabungan[i] = tab; totalAset[i] = saldo[i] + tab
Sisa unchanged (masuk - keluar + penyesuaian). Aman/Expected/Status computed from main saldo as today.
```
Loader: `SaldoAwalTabungan = settings.SaldoAwalTabungan + Σ(setor − tarik) of entries with bulan_anggaran < BulanMulaiRencana`; actuals = entries with bulan_anggaran ≥ start grouped by month; `PaidAdjustments` = existing tandai_lunas set ∪ plan_checks with platform_id not null (still excluding daily expense platform); `SavingsPaid` = plan_checks with platform_id null. Invariant: for every mode and month, `totalAset[i] = saldoWithoutSavings[i] + SaldoAwalTabungan(input)`.

RecordedBalanceCalculator.AtAsync: subtract Σ(setor − tarik) of savings entries with `cutoff < tanggal <= asOf` (same cutoff as transactions). Affects dashboard `saldoSekarang` and balance-adjustment `saldoTercatat` (correct: deposits leave the main account).

### Status rencana algorithm (S2, pure Domain)
```
R = Rencana-mode MonthResult(current), P = Proyeksi-mode MonthResult(current)
basis   = max(R.Keluar, 1)
selisih = P.TotalAset - R.TotalAset
persen  = clamp(round(selisih * 100m / basis, 1, MidpointRounding.AwayFromZero), -999.9, 999.9)
base    = persen >= 10 ? 0 : persen >= -5 ? 1 : persen >= -20 ? 2 : 3     // 0 sangat_on_track,1 on_track,2 waspada,3 melenceng
terlambat = platforms with jenis ∈ {pengeluaran_rutin, cicilan_utang}, not the daily expense platform,
            TanggalJatuhTempo d not null, due = min(d, DaysInMonth(current)), due < today.Day,
            rencana = Σplan(platform,current) > 0, paid = PaidAdjustments ∋ (platform,current),
            ev = RencanaStatusCalculator.Evaluate(rencana, Σactual(platform,current), paid), ev.Status ∈ {Belum, Sebagian}
            sisa = ev.Sisa
total   = Σ sisa
penalty = terlambat.Count == 0 ? 0 : (terlambat.Count >= 3 || total * 5 > basis) ? 2 : 1   // >20% of planned keluar
level   = min(base + penalty, 3); if P.Saldo < 0 → level = 4 (keluar_jalur)
levelDasar = base (or 4 if P.Saldo < 0)
```

## File map
### Backend
- [S1] backend/src/Planner.Domain/Entities/PlanCheck.cs — create — `Id, UserId, PlatformId?, Bulan, TransactionId?, SavingsEntryId?, CreatedAt` (pattern: Domain/Entities/BalanceAdjustment.cs:5)
- [S1] backend/src/Planner.Domain/Entities/SavingsEntry.cs — create — `Id, UserId, Tanggal, BulanAnggaran, Tipe, Nominal, Keterangan?, CreatedAt` + enum `SavingsTipe { Setor, Tarik }` (same pattern)
- [S1] backend/src/Planner.Domain/Entities/SavingsPlan.cs — create — `Id, UserId, Bulan, Nominal, CreatedAt, UpdatedAt` (pattern: Domain/Entities/PlanItem.cs)
- [S1] backend/src/Planner.Domain/Entities/UserSettings.cs — change — `long SaldoAwalTabungan`
- [S1] backend/src/Planner.Domain/Plans/RencanaStatus.cs + RencanaStatusCalculator.cs — create — wraps `BillStatusCalculator.Evaluate`, maps 1:1 (pattern: Domain/Bills/BillStatusCalculator.cs:5)
- [S1] backend/src/Planner.Domain/Plans/PlanCheckDate.cs — create — tanggal rule
- [S1] backend/src/Planner.Domain/Calculation/CashflowInput.cs, CashflowResult.cs, CashflowEngine.cs — change — savings (algorithm above)
- [S1] backend/src/Planner.Domain/Common/<file with ErrorCodes> — change — add `PLAN_ALREADY_CHECKED` (409 "Rencana sudah dicentang"), `NO_PLAN` (422 "Tidak ada rencana"), `SAVINGS_INSUFFICIENT` (422 "Saldo tabungan tidak cukup"), `SAVINGS_BALANCE_NEGATIVE` (409 "Saldo tabungan akan minus")
- [S1] backend/src/Planner.Infrastructure/Persistence/Configurations/BudgetConfigurations.cs — change — 3 configs + settings column (pattern: :109)
- [S1] backend/src/Planner.Infrastructure/Persistence/AppDbContext.cs, backend/src/Planner.Application/Abstractions/Abstractions.cs — change — `DbSet<PlanCheck> PlanChecks`, `DbSet<SavingsEntry> SavingsEntries`, `DbSet<SavingsPlan> SavingsPlans`
- [S1] backend/src/Planner.Infrastructure/Persistence/Migrations/<ts>_RealisasiTabungan.cs (+Designer, snapshot) — create (generated)
- [S1] backend/src/Planner.Application/Plans/PlanContracts.cs — change — `PlanCellStatusDto`, `PlanCheckRefDto`, `PlanGridTabunganDto`, `Status` on platform row, `Tabungan` on response, summary fields; `CreatePlanCheckRequest` + validator
- [S1] backend/src/Planner.Application/Plans/PlanService.cs — change — grid status maps, tabungan row, summary fields (pattern: :203)
- [S1] backend/src/Planner.Application/Plans/PlanCheckService.cs — create — check/uncheck platform rows (pattern: TransactionService.cs:69/:132)
- [S1] backend/src/Planner.Application/Savings/SavingsContracts.cs, SavingsService.cs — create — ledger, plan, fill, plan-checks, balance checks (pattern: Application/BalanceAdjustments/*)
- [S1] backend/src/Planner.Application/Calculation/CashflowInputLoader.cs, RecordedBalanceCalculator.cs — change — savings inputs, paid set, saldo utama
- [S1] backend/src/Planner.Application/Summary/SummaryContracts.cs — change — `MonthRowDto` + `MutasiTabungan, Tabungan, TotalAset` (append last)
- [S1] backend/src/Planner.Application/Settings/SettingsContracts.cs, SettingsService.cs — change — `SaldoAwalTabungan`
- [S1] backend/src/Planner.Api/Endpoints/PlanEndpoints.cs — change — `/api/plans/checks` POST/DELETE
- [S1] backend/src/Planner.Api/Endpoints/SavingsEndpoints.cs — create — `/api/savings*` (pattern: Api/Endpoints/BalanceAdjustmentEndpoints.cs:9)
- [S1] backend/tests/Planner.Domain.Tests/RencanaStatusCalculatorTests.cs, PlanCheckDateTests.cs, SavingsEngineTests.cs — create (pattern: BalanceAdjustmentEngineTests.cs)
- [S1] backend/tests/Planner.IntegrationTests/PlanCheckTests.cs, SavingsTests.cs — create; UserScopingTests.cs, SettingsTests.cs — change (pattern: BalanceAdjustmentTests.cs)
- [S2] backend/src/Planner.Domain/Calculation/StatusRencanaCalculator.cs — create — algorithm above (pure)
- [S2] backend/src/Planner.Application/Dashboard/DashboardContracts.cs, DashboardService.cs — change — `Tabungan`, `StatusRencana`
- [S2] backend/src/Planner.Application/Export/AiMarkdownExporter.cs — change — `## Tabungan` section (pattern: :234 AppendBalanceAdjustmentsAsync)
- [S2] backend/src/Planner.Infrastructure/Export/BackupExporter.cs — change — `SavingsEntries`, `SavingsPlans`, `PlanChecks`, settings `SaldoAwalTabungan` (pattern: :33, :129)
- [S2] backend/tests/Planner.Domain.Tests/StatusRencanaCalculatorTests.cs — create; backend/tests/Planner.IntegrationTests/DashboardTests.cs, AiMarkdownTests.cs, ExportTests.cs — change
### Frontend
- [S3] frontend/src/lib/api/types.ts — change — `RencanaStatus`
- [S3] frontend/src/lib/api/plans.ts — change — types + hooks below (pattern: `useSetCell`)
- [S3] frontend/src/lib/api/query-keys.ts — change — `savings: ["savings"]`, add `"savings"` to `invalidateMoney`
- [S3] frontend/src/components/rencana/plan-cell-status.tsx — create — realisasi amount, chip, checkbox, uncheck confirm
- [S3] frontend/src/components/rencana/savings-plan-row.tsx, savings-plan-sheet.tsx — create — Tabungan row group (rendered after the last jenis group, before footer) + edit sheet (Sheet + MoneyField; "Isi beberapa bulan" uses `/api/savings/plan/fill`)
- [S3] frontend/src/components/rencana/plan-grid.tsx, rencana-view.tsx — change — status under each cell, footer rows (pattern: plan-grid.tsx:54)
- [S3] frontend/src/mocks/fixtures-plans.ts, frontend/src/mocks/handlers/plans.ts — change — grid fixture with `status`/`tabungan`/new summary fields; handlers `/api/plans/checks`, `/api/savings/plan`, `/api/savings/plan/fill`, `/api/savings/plan-checks`
- [S3] frontend/src/components/rencana/plan-check.test.tsx — create; plan-grid-summary.test.tsx — change
- [S4] frontend/src/lib/api/savings.ts — create — `useSavings`, `useCreateSavingsEntry`, `useDeleteSavingsEntry` (pattern: lib/api/balance-adjustments.ts:31-61)
- [S4] frontend/src/lib/api/dashboard.ts, summary.ts, settings.ts — change — new fields
- [S4] frontend/src/app/(app)/tabungan/page.tsx — create (pattern: app/(app)/riwayat/page.tsx)
- [S4] frontend/src/components/savings/savings-view.tsx, savings-entry-sheet.tsx — create — list w/ running balance, setor/tarik sheet (SegmentedControl tipe, MoneyField, DatePicker, keterangan), delete (pattern: components/balance/balance-adjust-sheet.tsx, balance-adjustment-history.tsx)
- [S4] frontend/src/components/shell/nav-items.ts — change — `MORE_NAV` insert after Pinjaman: `{ href: "/tabungan", label: "Tabungan", icon: PiggyBank, description: "Setor, tarik, dan saldo tabungan" }`
- [S4] frontend/src/components/dashboard/status-rencana-card.tsx — create — 5-segment ring (chart-kit `Donut` with 5 equal segments, active segment highlighted, others muted) + label + persen + overdue list; placed in dashboard-view after InsightCard (pattern: bills-gauge-card.tsx)
- [S4] frontend/src/components/dashboard/dashboard-view.tsx, kpi-cards.tsx — change — card wiring; BalanceCard shows "Saldo utama", "Tabungan", "Total aset"
- [S4] frontend/src/components/summary/* — change — columns Tabungan, Total aset
- [S4] frontend/src/components/settings/<component editing saldoAwal> — change — MoneyField "Saldo awal tabungan"
- [S4] all FE files with UI text "Tabungan aman" except S3-owned files → "Ruang aman" (S3 relabels inside its own files)
- [S4] frontend/src/mocks/fixtures.ts, handlers/dashboard.ts, handlers/index.ts — change; handlers/savings.ts — create (`/api/savings`, `/api/savings/entries`)
- [S4] frontend/src/components/savings/savings.test.tsx, components/dashboard/status-rencana-card.test.tsx — create; dashboard.test.tsx — change

## Interfaces
Backend (S1 → S2/S3/S4):
- `public enum RencanaStatus { Belum, Sebagian, Lunas, Lebih, TanpaRencana }` · `public sealed record RencanaEvaluation(RencanaStatus Status, long Sisa, long Lebih);` · `public static RencanaEvaluation? RencanaStatusCalculator.Evaluate(long rencana, long realisasi, bool manualLunas)` (null iff rencana = 0 and realisasi = 0).
- `public static DateOnly PlanCheckDate.For(YearMonth bulan, DateOnly today, int? tanggalJatuhTempo)` — bulan == month(today) → today; else d → day min(d, DaysInMonth); null → last day.
- `CashflowInput` appended optional params: `long SaldoAwalTabungan = 0, IReadOnlyList<SavingsPlanAmount>? SavingsPlans = null, IReadOnlyList<SavingsActualAmount>? SavingsActuals = null, IReadOnlySet<YearMonth>? SavingsPaid = null`; `record SavingsPlanAmount(YearMonth Month, long Nominal)`; `record SavingsActualAmount(YearMonth Month, long Setor, long Tarik)`.
- `MonthResult` appended: `long MutasiTabungan = 0, long Tabungan = 0, long TotalAset = 0` (engine always sets TotalAset).
- `public Task<long> SavingsService.BalanceAsync(CancellationToken ct)` — saldoAwalTabungan + Σsetor − Σtarik (all entries). Used by S2.
- `PlanCellStatusDto(long Rencana, long Realisasi, long Sisa, long Lebih, RencanaStatus Status, bool Checked, bool DitandaiLunas, bool Checkable, PlanCheckRefDto? Check)`; `PlanCheckRefDto(Guid? AutoId, long? AutoNominal)`; `PlanGridTabunganDto(long Total, IReadOnlyDictionary<YearMonth, SavingsPlanCellDto> Cells, IReadOnlyDictionary<YearMonth, PlanCellStatusDto> Status)`; `SavingsPlanCellDto(long Nominal)`.
- S2 contracts: `DashboardTabungan(long SaldoUtama, long SaldoTabungan, long TotalAset, long RencanaBulanIni, long SetorBulanIni)`; `enum StatusRencanaLevel { SangatOnTrack, OnTrack, Waspada, Melenceng, KeluarJalur }`; `DashboardTerlambat(Guid PlatformId, string Name, Jenis Jenis, DateOnly JatuhTempo, long Rencana, long Realisasi, long Sisa, RencanaStatus Status)`; `DashboardStatusRencana(StatusRencanaLevel Level, StatusRencanaLevel LevelDasar, decimal Persen, long Selisih, long AsetProyeksi, long AsetRencana, long SaldoProyeksi, long KeluarRencana, IReadOnlyList<DashboardTerlambat> Terlambat, long TotalTerlambat)`; `DashboardResponse` appended `DashboardTabungan Tabungan, DashboardStatusRencana? StatusRencana`.
- Pure S2 domain: `StatusRencanaResult StatusRencanaCalculator.Compute(MonthResult rencana, MonthResult proyeksi, IReadOnlyList<OverdueCandidate> candidates, DateOnly today)`; `record OverdueCandidate(Guid PlatformId, string Name, Jenis Jenis, int TanggalJatuhTempo, long Rencana, long Realisasi, bool Paid)`.

Frontend (TS, S3 in plans.ts/types.ts; S4 in savings.ts/dashboard.ts):
```ts
export type RencanaStatus = "belum" | "sebagian" | "lunas" | "lebih" | "tanpa_rencana";
export type PlanCellStatus = { rencana: number; realisasi: number; sisa: number; lebih: number; status: RencanaStatus;
  checked: boolean; ditandaiLunas: boolean; checkable: boolean; check: { autoId: string | null; autoNominal: number | null } | null };
// PlanPlatformRow += status: Record<Month, PlanCellStatus>
export type PlanTabunganRow = { total: number; cells: Record<Month, { nominal: number }>; status: Record<Month, PlanCellStatus> };
// PlanGrid += tabungan: PlanTabunganRow
// PlanMonthRow += realisasiSisa: number | null; mutasiTabungan: number; tabungan: number; totalAset: number  (null in NullSummary)
useCheckPlan(): mutation ({ platformId, bulan }) => POST /api/plans/checks → PlanCellStatus
useUncheckPlan(): mutation ({ platformId, bulan }) => DELETE /api/plans/checks?platformId=&bulan=
useSetSavingsPlan(): ({ bulan, nominal }) => PUT /api/savings/plan
useFillSavingsPlan(): ({ from, to, nominal, onlyEmpty }) => POST /api/savings/plan/fill
useCheckSavingsPlan(): ({ bulan }) => POST /api/savings/plan-checks · useUncheckSavingsPlan(): ({ bulan }) => DELETE /api/savings/plan-checks?bulan=
// all onSuccess: invalidateMoney(qc)   (which now includes "savings")

export type SavingsTipe = "setor" | "tarik";
export type SavingsEntry = { id: string; tanggal: DateStr; bulanAnggaran: Month; tipe: SavingsTipe; nominal: number;
  keterangan: string | null; saldoSetelah: number; dariRencana: boolean; createdAt: string };
export type SavingsLedger = { saldoAwal: number; saldo: number; entries: SavingsEntry[] };
export type SavingsEntryInput = { tanggal: DateStr; tipe: SavingsTipe; nominal: number; keterangan?: string | null; bulanAnggaran?: Month };
export type StatusRencanaLevel = "sangat_on_track" | "on_track" | "waspada" | "melenceng" | "keluar_jalur";
export type DashboardStatusRencana = { level: StatusRencanaLevel; levelDasar: StatusRencanaLevel; persen: number; selisih: number;
  asetProyeksi: number; asetRencana: number; saldoProyeksi: number; keluarRencana: number;
  terlambat: { platformId: string; name: string; jenis: Jenis; jatuhTempo: DateStr; rencana: number; realisasi: number; sisa: number; status: RencanaStatus }[];
  totalTerlambat: number };
// Dashboard += tabungan: { saldoUtama; saldoTabungan; totalAset; rencanaBulanIni; setorBulanIni } (numbers); statusRencana: DashboardStatusRencana | null
// Settings += saldoAwalTabungan: number · Summary MonthRow += mutasiTabungan, tabungan, totalAset
```
UI copy (final):
- Chips — expense: belum "Belum", sebagian "Sebagian", lunas "Lunas", lebih "Lebih", tanpa_rencana "Tanpa rencana"; income: lunas "Diterima" (others same); Tabungan row: lunas "Disetor".
- Checkbox aria-label `Centang {nama} {Bulan Tahun}`; disabled tandai-lunas tooltip "Sudah ditandai lunas dari Tagihan". Uncheck confirm (only when `check.autoId`): title "Batalkan centang?", body "Transaksi otomatis {Rp autoNominal} juga akan dihapus." (Tabungan: "Setoran otomatis {Rp} juga akan dihapus."), buttons "Batalkan centang" / "Kembali". Errors: show API `detail`.
- Footer labels: "Realisasi", "Selisih", "Ke tabungan", "Saldo utama", "Tabungan", "Total aset"; future months show "—". Tabungan row label "Tabungan" with caption "Rencana setor".
- Tabungan page: title "Tabungan", stat "Saldo tabungan", button "Setor" / "Tarik", sheet titles "Setor ke tabungan" / "Tarik dari tabungan", fields "Tanggal", "Nominal", "Keterangan (opsional)", submit "Simpan"; empty state "Belum ada catatan tabungan."; delete confirm "Hapus catatan ini?"; badge for `dariRencana` "Dari rencana".
- Gauge: title "Status rencana"; labels sangat_on_track "Sangat on track", on_track "On track", waspada "Waspada", melenceng "Melenceng", keluar_jalur "Keluar jalur"; subline "{persen}% dari rencana keluar bulan ini" (sign shown); overdue heading "Lewat jatuh tempo" item "{name} · sisa {Rp}"; null → card shows "Rencana belum dimulai".
- Relabel: "Tabungan aman" → "Ruang aman" everywhere in UI.

## Tests
S1 Domain:
- `RencanaStatusCalculatorTests.Evaluate_Matrix` — (1000,0,false)→Belum sisa 1000; (1000,400,false)→Sebagian sisa 600; (1000,1000,false)→Lunas; (1000,1300,false)→Lebih lebih 300; (1000,0,true)→Lunas sisa 0; (0,0,false)→null; (0,500,false)→TanpaRencana. Existing `BillStatusCalculatorTests` unchanged and green.
- `PlanCheckDateTests` — (2026-12, today 2026-12-10, 5)→2026-12-10; (2027-02, today 2027-03-10, 31)→2027-02-28; (2027-02, …, 15)→2027-02-15; (2027-02, …, null)→2027-02-28.
- `SavingsEngineTests.NoSavings_ResultsIdenticalToBaseline` — seed input from `SeedFixture`, all 3 modes: every MonthResult equal to pre-feature values; Tabungan 0; TotalAset = Saldo.
- `SavingsEngineTests.Rencana_PlannedDeposit_ReducesSaldo` — SaldoAwal 10,000,000; Dec-2026 masuk 5,000,000, keluar 3,000,000, plan setor 1,000,000 → Saldo 11,000,000, MutasiTabungan 1,000,000, Tabungan 1,000,000, TotalAset 12,000,000, Sisa 2,000,000.
- `SavingsEngineTests.Realisasi_Withdrawal_IncreasesSaldo` — SaldoAwalTabungan 1,000,000; Nov setor 2,000,000, Dec tarik 500,000 → Tabungan Nov 3,000,000, Dec 2,500,000; Saldo Dec = baseline − 1,500,000.
- `SavingsEngineTests.Proyeksi_CurrentMonth_Rule` — plan 1,000,000, setor 400,000, tarik 100,000 → MutasiTabungan 900,000; with SavingsPaid ∋ current → 300,000; past month uses actual; future uses plan.
- `SavingsEngineTests.TotalAsetInvariant_AllModes` — with mixed savings data, `TotalAset[i] − baselineSaldo[i] == SaldoAwalTabungan` for every month & mode.
S1 Integration (`TestClock` today 2026-12-10 unless noted):
- `PlanCheckTests.Check_NoRealisasi_CreatesTransactionForFullPlan` — plan 1,500,000 Dec → 201; one transaction nominal 1,500,000, tanggal 2026-12-10, bulanAnggaran 2026-12, keterangan "Realisasi rencana"; response status "lunas", checked true, check.autoNominal 1,500,000.
- `PlanCheckTests.Check_Partial_CreatesRemainder` — existing tx 500,000 → new tx 1,000,000.
- `PlanCheckTests.Check_RealisasiAtOrAbovePlan_NoTransaction` — realisasi 1,600,000 → 201, check.autoId null, transaction count unchanged, status "lunas", lebih 100,000.
- `PlanCheckTests.Check_PastMonth_UsesDueDay` — today 2027-03-10, due 31, bulan 2027-02 → tanggal 2027-02-28.
- `PlanCheckTests.Check_Income_CreatesIncomeTransaction` — pemasukan plan 8,000,000 → tx 8,000,000; status "lunas".
- `PlanCheckTests.Check_Errors` — future month 422 ADJUSTMENT_FUTURE_MONTH; daily expense & daily income platform 409 PLATFORM_DAILY_LINKED; no plan 422 NO_PLAN; twice 409 PLAN_ALREADY_CHECKED; archived 422 PLATFORM_ARCHIVED.
- `PlanCheckTests.Check_TandaiLunasExists_Returns409` — 409 ADJUSTMENT_EXISTS; grid cell `ditandaiLunas` true, `checkable` false.
- `PlanCheckTests.Uncheck_DeletesCheckAndAutoTransaction` — 204; transaction gone; grid status "belum", checked false.
- `PlanCheckTests.DeleteAutoTransaction_RemovesCheck` — DELETE /api/transactions/{autoId} → grid cell checked false, status "belum"; re-check succeeds.
- `PlanCheckTests.Check_Cicilan_ReevaluatesLoan` — checking the last remaining installment yields the same loan status as creating that transaction manually via POST /api/transactions.
- `PlanCheckTests.Proyeksi_CheckedCell_UsesActual` — check, then PUT auto tx nominal 800,000 → Proyeksi current month byPlatform = 800,000 (not 1,500,000).
- `PlanCheckTests.Grid_StatusOnlyUpToCurrentMonth` — from 2026-12 to 2027-02 → status keys = ["2026-12"].
- `PlanCheckTests.Grid_ManualTransactionShowsRealisasi` — plan 1,000,000, manual tx 700,000 → status "sebagian", realisasi 700,000, sisa 300,000, checked false.
- `PlanCheckTests.Grid_DailyLinkedRow_NotCheckable` — checkable false.
- `PlanCheckTests.Grid_SummaryRealisasiAndSavingsFields` — realisasiSisa = Realisasi sisa; totalAset = saldo + tabungan; future month realisasiSisa null.
- `SavingsTests.CreateSetor_RunningBalance` — saldoAwalTabungan 1,000,000 + setor 500,000 → saldoSetelah 1,500,000; GET saldo 1,500,000.
- `SavingsTests.Tarik_ExceedingBalance_Returns422` — tarik 1,600,000 → 422 SAVINGS_INSUFFICIENT, saldoTersedia 1,500,000.
- `SavingsTests.BackdatedTarik_MakingLaterBalanceNegative_Returns422` — setor 1,000,000 (12-05), tarik 1,000,000 (12-08); tarik 100,000 dated 12-06 → 422, saldoTersedia 0.
- `SavingsTests.DeleteSetor_WouldGoNegative_Returns409` — 409 SAVINGS_BALANCE_NEGATIVE, tanggal of the tarik; entry still present.
- `SavingsTests.FutureTanggal_Returns400` — errors.tanggal "Tanggal tidak boleh di masa depan."
- `SavingsTests.RecordedBalance_ExcludesSavings` — setor 500,000 → GET /api/balance-adjustments/preview?tanggal=today saldoTercatat lower by 500,000.
- `SavingsTests.SavingsPlan_PutZero_DeletesRow` and `SavingsPlan_Fill` — 12 months updated.
- `SavingsTests.SavingsPlanCheck_CreatesSetorForRemainder` — plan 1,000,000, setor 300,000 → new setor 700,000 keterangan "Setoran rencana", dariRencana true; uncheck deletes it.
- `SavingsTests.SavingsPlanCheck_UncheckWouldGoNegative_Returns409` — check (setor 1,000,000), tarik 1,000,000, uncheck → 409; check & entry remain.
- `SavingsTests.DeleteLinkedEntry_RemovesCheck` — grid tabungan status checked false.
- `SavingsTests.Summary_IncludesSavingsFields` — realisasi mode totalAset = saldo + tabungan.
- `SettingsTests.SaldoAwalTabungan_DefaultAndUpdate` — default 0; set 2,000,000 round-trips; lowering below withdrawals → 409 SAVINGS_BALANCE_NEGATIVE.
- `UserScopingTests.PlanChecksAndSavings_AreUserScoped` — user B: DELETE A's check → 404, DELETE A's entry → 404, GET /api/savings empty, grid shows no A checks.
S2:
- `StatusRencanaCalculatorTests.Thresholds` — basis 10,000,000: selisih 0 → on_track 0.0; +1,000,000 → sangat_on_track 10.0; −500,000 → on_track (−5.0 boundary); −600,000 → waspada; −2,000,000 → waspada (−20.0 boundary); −2,500,000 → melenceng.
- `StatusRencanaCalculatorTests.OverduePenalty` — 1 overdue sisa 1,000,000 on base on_track → waspada; 3 overdue → melenceng; 1 overdue sisa 2,500,000 (>20%) → melenceng; base melenceng + overdue → melenceng; due == today.Day → not overdue; due 31 in Feb with today 2027-02-28 → not overdue; Paid → not overdue.
- `StatusRencanaCalculatorTests.NegativeProjectedSaldo_KeluarJalur` — P.Saldo −1 → keluar_jalur even with selisih ≥ 0.
- `StatusRencanaCalculatorTests.ZeroPlannedKeluar_Clamped` — R.Keluar 0, selisih 50,000 → persen 999.9.
- `DashboardTests.StatusRencana_OverdueListed` — platform due 5, plan 1,200,000, no tx → terlambat[0] {name, jatuhTempo 2026-12-05, sisa 1,200,000, status "belum"}, totalTerlambat 1,200,000.
- `DashboardTests.StatusRencana_CheckedOrDailyNotOverdue` — checked row and daily expense platform absent from terlambat.
- `DashboardTests.StatusRencana_NullBeforePlanStart`.
- `DashboardTests.Tabungan_Figures` — saldoUtama + saldoTabungan == totalAset; saldoUtama == saldoSekarang.
- `AiMarkdownTests.Markdown_IncludesTabungan` — contains "## Tabungan" with saldo and entries; with no savings shows "Belum ada catatan tabungan.".
- `ExportTests.Backup_IncludesSavings` — backup.json has `savingsEntries`, `savingsPlans`, `planChecks` arrays and `settings.saldoAwalTabungan`.
S3 (vitest + MSW):
- `plan-check.test.tsx › shows realisasi and status chip for months up to current` — "Sebagian" and realisasi amount in Dec cell; no chip/checkbox in Jan.
- `› income lunas renders Diterima` · `› tabungan lunas renders Disetor`.
- `› daily-linked row has no checkbox` · `› tandai lunas cell is checked and disabled`.
- `› checking posts platformId and bulan` — MSW receives `{platformId, bulan:"2026-12"}`; grid refetched.
- `› unchecking with auto transaction confirms then deletes` — dialog text "Transaksi otomatis Rp1.500.000 juga akan dihapus." (format via existing money formatter); DELETE called with query params.
- `› API error detail is shown` — 409 PLAN_ALREADY_CHECKED → "Rencana ini sudah dicentang." visible.
- `› tabungan row edit calls PUT /api/savings/plan`.
- `plan-grid-summary.test.tsx › footer shows Realisasi, Selisih, Saldo utama, Tabungan, Total aset` — future month cells "—".
S4:
- `savings.test.tsx › lists entries newest first with running balance`; `› setor sheet posts entry`; `› tarik over balance shows detail`; `› delete 409 shows detail`; `› uses DatePicker/MoneyField, no native controls` (existing no-native test stays green).
- `app-shell.test.tsx` or nav test › `MORE_NAV contains Tabungan /tabungan`.
- `status-rencana-card.test.tsx › renders level label and highlights active segment` — "Waspada", active segment `aria-current="true"` (or data-active), 5 segments; `› lists overdue platforms`; `› null shows "Rencana belum dimulai"`.
- `dashboard.test.tsx › shows Ruang aman and saldo utama/tabungan/total aset`.

## Review focus
- RF-1 [S1] Auto transaction deleted from the transaction log must not leave a dangling check (FK cascade) → test: `PlanCheckTests.DeleteAutoTransaction_RemovesCheck`
- RF-2 [S1] Backdated withdrawal (or deleting a deposit) that is fine at its own date but drives a later running balance below zero → test: `SavingsTests.BackdatedTarik_MakingLaterBalanceNegative_Returns422`
- RF-3 [S1] Records that predate the change: users with no savings must get byte-identical engine results → test: `SavingsEngineTests.NoSavings_ResultsIdenticalToBaseline`
- RF-4 [S1] Existing `tandai_lunas` rows: no double realisation, checkbox disabled, still paid in Proyeksi → test: `PlanCheckTests.Check_TandaiLunasExists_Returns409`
- RF-5 [S1] New tables honour the per-user query filter on every endpoint (incl. delete by id/query) → test: `UserScopingTests.PlanChecksAndSavings_AreUserScoped`

## Decisions & assumptions
- D1 FK `plan_checks.transaction_id` / `savings_entry_id` ON DELETE **CASCADE** (not SET NULL): a check that created a transaction means "settled by that transaction"; if the user deletes it, the cell must fall back to Belum/Sebagian. SET NULL would leave a check with actual < plan that Proyeksi treats as paid, silently overstating saldo. Checks with null `transaction_id` exist only when realisasi ≥ rencana at check time; if realisasi later drops, the check still marks the cell `lunas` (same semantics as `tandai_lunas`).
- D2 One `plan_checks` table for platform rows and the Tabungan row (`platform_id` null), unique NULLS NOT DISTINCT. The plan-check link lives on `plan_checks` (FK to the entry), not on `savings_entries`.
- D3 Savings plan = separate `savings_plans` table rendered as a virtual row; no new `Jenis` value (no enum/migration churn in platforms, bills, summaries).
- D4 Savings ledger uses `tipe` (`setor`/`tarik`) + positive `nominal`, matching transactions' positive-nominal convention. `bulan_anggaran` defaults to calendar month of `tanggal` (no salary-cutoff rule). No edit endpoint (delete + re-add). No entry limit/pagination.
- D5 `saldo_awal_tabungan` added (default 0) = savings balance before the first recorded entry. Engine opening savings = it + net entries before `bulan_mulai_rencana`, so the page balance equals engine Tabungan for the current month.
- D6 Tabungan-row realisasi counts setor only; withdrawals don't "un-pay" the monthly deposit target.
- D7 Check endpoints reuse existing codes (ADJUSTMENT_FUTURE_MONTH, PLATFORM_DAILY_LINKED, PLATFORM_ARCHIVED, ADJUSTMENT_EXISTS) and add 4 new codes listed in File map. Unchecking deletes the auto transaction even if the user edited it.
- D8 Status rencana compares **total aset** (Saldo + Tabungan) Proyeksi vs Rencana instead of main saldo only — identical when no savings, and avoids penalising extra deposits / rewarding withdrawals. Keluar jalur still uses projected **main** saldo < 0. Thresholds: ≥ +10% sangat on track, ≥ −5% on track, ≥ −20% waspada, else melenceng; overdue penalty +1 (any) / +2 (≥ 3 rows or overdue sisa > 20% of planned keluar), capped at melenceng. Rows without `TanggalJatuhTempo` are never overdue.
- D9 BillService/Tagihan unchanged: a check either creates the remaining transaction (bill becomes Lunas naturally) or realisasi already ≥ rencana.
- D10 Copy-month (`POST /api/plans/copy-month`) does not copy savings plans — non-blocking follow-up. Backup restore/import doesn't exist; backup export only.
- D11 Optional extras included: overdue list inside the gauge card (cheap, data already computed). Nothing else added.
- No open business questions.
