# Iterasi 2 — UX Rencana/Tabungan, pacing biaya hidup, peringatan

Size: Large · Spec in English with Indonesian domain terms. All user-facing copy is final Bahasa Indonesia. Source of the requirement: the user-approved design notes (7 points + 4 decisions), condensed below.

## Repo context
- The conventions in `docs/specs/realisasi-tabungan.md` § Repo context apply unchanged: clean architecture, snake_case, `DomainException`/`ErrorCodes`/`ErrorCatalog`, `MonthBoundsGuard`, integer Rupiah `long`, `YearMonth` `"2026-12"`, dates `"yyyy-MM-dd"`, commands, MSW mocks, and the no-native-controls rule. Read that section; don't re-explore.
- `IClock.CurrentMonth` = **calendar** month of `Today` (Asia/Jakarta, `Infrastructure/Time/AppClock.cs:12`). `BudgetMonthRule.Default` (`Application/Transactions/BudgetMonthRule.cs:8`): `Jenis.Pemasukan` dated day ≥ `TanggalBatasGaji` → next budget month; other jenis → own month. Daily entries store `BulanAnggaran = YearMonth.From(tanggal)` (`Daily/DailyEntryService.cs:65`).
- Plan cell write: `PUT /api/plans/cell` `{platformId, bulan, nominal, catatan?}` (`PlanService.PutCellAsync`, `:76`). `nominal 0` removes the manual item. Omitting `catatan` keeps it (`CatatanProvided`). Loan items → 409 locked. FE hook `useSetCell` (`frontend/src/lib/api/plans.ts:79`).
- Savings plan write: `PUT /api/savings/plan` `{bulan, nominal}` (hook `useSetSavingsPlan`, `plans.ts:123`).
- Archive: `POST /api/platforms/{id}/archive` → `PlatformService.SetArchivedAsync` (`Application/Platforms/PlatformService.cs:83`). FE `useArchivePlatform` in `components/platform/platform-list.tsx:19` (toast with "Urungkan").
- Engine `MonthResult` has `Masuk, Keluar, ByPlatform, MutasiTabungan` (`Domain/Calculation/CashflowResult.cs:5`). Proyeksi current month = `max(actual, planned)` per platform (`CashflowEngine.cs:256`).
- Dashboard `DashboardService` (`Application/Dashboard/DashboardService.cs`). Bills of the current month = `billService.GetMonthAsync(cur)` with `Sisa` and `Status`.

## Requirement
- AC-1 Rencana cells for months ≤ current (expenses, instalments and savings: any month) show a **round status circle** left of the amount: empty = belum, orange = sebagian, green = lunas/diterima/disetor/lebih. The circle is the check toggle when `checkable`. Hover/focus (desktop) → tooltip; tap on the amount (touch) → popover with the same info: status label, Rencana, Realisasi, Sisa (+ Lebih when > 0).
- AC-2 Inline edit of Rencana cells (empty, or a single manual item with no loan): Enter saves, Esc cancels, blur saves if changed. Cells with loan items and Daily Budget rows keep the existing modal/sheet.
- AC-3 Every checklist in the app is round (custom control; native `type="checkbox"` banned), including the dashboard bills list.
- AC-4 Checking a `Jenis.Pemasukan` row creates the transaction dated on **payday**: day `platform.TanggalJatuhTempo ?? settings.TanggalBatasGaji` in month **M−1** for budget month M (clamped to month end), even if that date is not today.
- AC-5 Archiving a platform deletes its manual plan items for months ≥ current month that have no realisasi (no transaction on that platform+month). Archived rows are hidden in the Rencana grid. Past history stays in Summary. Platforms archived before this release are cleaned once by a data migration.
- AC-6 Pacing biaya hidup (Daily Budget platform = `settings.DailyExpensePlatformId`), period = payday to payday: jatah/hari, jatah/minggu, terpakai vs seharusnya, sisa jatah per hari (capped by saldo tersedia after unpaid bills and the unpaid savings deposit). Shown on the Dashboard.
- AC-7 Tabungan page: no modal. A dashed rounded "+" tile expands into an inline form (Setor/Tarik, tanggal, nominal, keterangan, Simpan/Batal). The Tabungan row in Rencana is inline-editable like AC-2.
- AC-8 Per month ≥ current: `sisaUntukHidup = masuk − keluar (excluding the Daily Budget platform) − setoran tabungan (net)`. If it is < estimasi biaya hidup → yellow warning per month in Rencana and on the Dashboard, even when the saldo is not negative.
- AC-9 Estimasi biaya hidup = average realisasi of the Daily Budget platform over the last 3 completed payday periods. Dashboard card: rata-rata, tren, vs rencana.

## Slices
- S1 BE — payday date for gaji checks, archive cleanup, hidden archived rows, one-off migration — AC-4, AC-5. Owner `be-1`.
- S2 BE — `GET /api/living-cost` (pacing, estimasi, peringatan) — AC-6, AC-8, AC-9. Owner `be-1`. Independent of S1 (disjoint files).
- S3 FE — `RoundCheck`, status circle + tooltip/popover, inline cell edit, round checklists app-wide — AC-1, AC-2, AC-3. Owner `fe-1`.
- S4 FE — Tabungan inline tile, inline Tabungan plan row, archive confirm copy — AC-5 (FE), AC-7. Owner `fe-1`. Depends on S3 (`InlineAmountInput`, `RoundCheck`, platform-list edits).
- S5 FE — living-cost API hook, pacing + estimasi cards, warnings in Dashboard and Rencana — AC-6, AC-8, AC-9. Owner `fe-2`. Depends on S3 (it touches `plan-grid.tsx`/`rencana-view.tsx` after S3). Mocks from this contract.
- Order: round 1 [S1 ∥ S3] → round 2 [S2 ∥ S4 ∥ S5] (S4 and S5 have disjoint files).

## API contract
### Changed: POST /api/plans/checks (behaviour only)
Request/response unchanged. For a `jenis = pemasukan` platform the created transaction has `tanggal = PlanCheckDate` per AC-4. Example: bulan `2026-12`, batas 25, no due day → `tanggal "2026-11-25"`, `bulanAnggaran "2026-12"`. Other jenis keep the existing rule (current month → today; past → due day or month end). `pemasukan_tambahan` is unchanged.

### Changed: POST /api/platforms/{id}/archive
- Response 200: unchanged `PlatformDto`.
- Side effect (same DB transaction): delete `plan_items` where `platform_id = id AND bulan >= CurrentMonth AND loan_id IS NULL AND NOT EXISTS (transaction on platform_id + bulan_anggaran = bulan)`, and the `plan_checks` for the same (platform, bulan).
- New error 409 `PLATFORM_IN_USE` (existing code): the platform has loan-derived plan items with `bulan >= CurrentMonth`. Detail: `"Platform masih dipakai pinjaman yang berjalan. Selesaikan atau hapus pinjamannya dulu."` Nothing is deleted or archived.
- Unarchive does not restore deleted plans.

### Changed: GET /api/plans/grid
Rows with `isActive = false` are never returned (was: shown when they had cells). Summary/footer numbers unchanged (engine still includes all plan items).

### New: GET /api/living-cost?from=2026-12&to=2027-12
- Auth: authenticated user, own data (global filter).
- Query: `from`, `to` optional `YearMonth`. Defaults: `from = CurrentMonth`, `to = CurrentMonth + DashboardService.ProjectionMonthsAhead`. Same validation and messages as `/api/plans/grid` (`to ≥ from`, ≤ 36 months, `MonthBoundsGuard.NotAfterWindow`) → 400 `VALIDATION_FAILED`.
- Response 200 (golden numbers from Tests S2):
```json
{
  "dailyPlatformId": "6f1c…",
  "pacing": {
    "bulan": "2026-12", "periodeMulai": "2026-11-25", "periodeSelesai": "2026-12-24",
    "hariPeriode": 30, "hariBerjalan": 9, "hariTersisa": 22,
    "rencana": 3000000, "terpakai": 1200000, "seharusnya": 900000, "selisih": -300000,
    "jatahPerHari": 100000, "jatahPerMinggu": 700000,
    "sisaJatah": 1800000, "sisaJatahPerHariRencana": 81818, "sisaJatahPerHari": 45454,
    "saldoSekarang": 5000000, "tagihanBelumDibayar": 4000000, "setoranBelum": 0,
    "saldoTersedia": 1000000, "dibatasiSaldo": true, "proyeksiAkhirPeriode": -800000
  },
  "estimasi": {
    "rataRata": 2866667, "jumlahBulan": 3, "tren": "naik",
    "rencanaBulanIni": 3000000, "selisihVsRencana": 133333,
    "bulan": [
      { "bulan": "2026-09", "periodeMulai": "2026-08-25", "periodeSelesai": "2026-09-24", "realisasi": 2600000, "rencana": 3000000 },
      { "bulan": "2026-10", "periodeMulai": "2026-09-25", "periodeSelesai": "2026-10-24", "realisasi": 3100000, "rencana": 3000000 },
      { "bulan": "2026-11", "periodeMulai": "2026-10-25", "periodeSelesai": "2026-11-24", "realisasi": 2900000, "rencana": 3000000 }
    ]
  },
  "peringatan": [
    { "bulan": "2027-01", "masuk": 10000000, "keluarNonHidup": 4500000, "setoranTabungan": 3000000,
      "sisaUntukHidup": 2500000, "estimasi": 2866667, "kurang": 366667 }
  ]
}
```
- `dailyPlatformId = null` (not configured) → `pacing: null, estimasi: null, peringatan: []`.
- `estimasi: null` when there are no completed periods with data → `peringatan: []`.
- `tren`: `"naik" | "turun" | "stabil"` (snake_case enum serialiser).
- Field rules (all integer Rupiah; divisions use **floor** on non-negative values unless stated):

| Field | Rule |
|---|---|
| `bulan` (pacing) | `BudgetMonthRule.Default(today, Pemasukan, batas)` (today 3 Dec, batas 25 → `2026-12`; 26 Dec → `2027-01`) |
| `periodeMulai(M)` | date(M−1, clamp(batas, 1, daysIn(M−1))); `periodeSelesai(M) = periodeMulai(M+1) − 1 day` |
| `hariPeriode` | Selesai − Mulai + 1 |
| `hariBerjalan` / `hariTersisa` | today − Mulai + 1 / Selesai − today + 1 (both include today) |
| `rencana` | Σ plan items of the daily platform for budget month `bulan` |
| `terpakai` | Σ daily-platform transactions with `Tanggal ∈ [Mulai, today]` (by **date**, not `BulanAnggaran`) |
| `seharusnya` | floor(rencana × hariBerjalan / hariPeriode); `selisih = seharusnya − terpakai` (negative = boros) |
| `jatahPerHari` / `jatahPerMinggu` | floor(rencana / hariPeriode) / floor(rencana × 7 / hariPeriode) |
| `sisaJatah` | rencana − terpakai (may be negative) |
| `sisaJatahPerHariRencana` | floor(max(0, sisaJatah) / hariTersisa) |
| `saldoSekarang` | `RecordedBalanceCalculator.AtAsync(today)` (same as the Dashboard `saldoSekarang`) |
| `tagihanBelumDibayar` | Σ `Sisa` of current-calendar-month bills with status `belum_bayar`/`sebagian`, excluding the daily platform |
| `setoranBelum` | savings plan (cur) − setor (cur), min 0; 0 if the savings plan of cur is checked |
| `saldoTersedia` | saldoSekarang − tagihanBelumDibayar − setoranBelum |
| `sisaJatahPerHari` | min(sisaJatahPerHariRencana, floor(max(0, saldoTersedia) / hariTersisa)) |
| `dibatasiSaldo` | saldoTersedia < max(0, sisaJatah) |
| `proyeksiAkhirPeriode` | saldoTersedia − max(0, sisaJatah) |
| `estimasi.bulan[]` | the 3 periods M−3..M−1 before pacing `bulan`, keeping only those with `periodeSelesai ≥` the date of the first-ever daily-platform transaction; `realisasi` = Σ by date in the period; `rencana` = plan of that M |
| `rataRata` | Σ realisasi / jumlahBulan, rounded half away from zero |
| `tren` | n < 2 → `stabil`; else newest vs oldest: diff > 5% of oldest → `naik`, < −5% → `turun`, else `stabil` |
| `selisihVsRencana` | rencanaBulanIni − rataRata (`rencanaBulanIni` = pacing `rencana`) |
| `peringatan[]` | for each month m in [max(from, CurrentMonth), to] from **Proyeksi** engine: `masuk = Masuk`, `keluarNonHidup = Keluar − ByPlatform[daily]`, `setoranTabungan = MutasiTabungan` (net setor − tarik), `sisaUntukHidup = masuk − keluarNonHidup − setoranTabungan`; include only if `sisaUntukHidup < rataRata`; `kurang = rataRata − sisaUntukHidup` |

## Data
- No schema change.
- Migration `<ts>_ArchivedPlanCleanup` (data only): `migrationBuilder.Sql(ArchivedPlanCleanupSql.Sql)`. The SQL deletes `plan_checks` and then `plan_items` for platforms with `is_active = false`, `loan_id IS NULL`, `bulan >= date_trunc('month', now() AT TIME ZONE 'Asia/Jakarta')::date`, and no `transactions` row with the same `platform_id` + `bulan_anggaran`. `Down`: no-op with a comment ("data deletion, restore from backup.json").
- Why a migration and not a startup fix: EF's `__EFMigrationsHistory` guarantees it runs exactly once per database, inside the migration transaction. It needs no new startup code path or "already done" flag. It runs at the same point the app already applies migrations.
- Existing data: past-month plans of archived platforms stay (Summary history). Archived platforms with loan items ahead keep those items (they are hidden in the grid but still counted by the engine; see RF-3).

## File map
### Backend
- [S1] backend/src/Planner.Domain/Plans/PlanCheckDate.cs — change — new signature (Interfaces); Pemasukan payday rule
- [S1] backend/src/Planner.Application/Plans/PlanCheckService.cs — change — pass `platform.Jenis` + settings `TanggalBatasGaji` (`:81`)
- [S1] backend/src/Planner.Application/Platforms/PlatformService.cs — change — `SetArchivedAsync` (`:83`): loan guard → 409, delete rule, one `SaveChangesAsync` inside a DB transaction (pattern: `TransactionService.cs:69`)
- [S1] backend/src/Planner.Application/Plans/PlanService.cs — change — `:55` filter `p.IsActive` only
- [S1] backend/src/Planner.Infrastructure/Persistence/ArchivedPlanCleanupSql.cs — create — `public const string Sql`
- [S1] backend/src/Planner.Infrastructure/Persistence/Migrations/<ts>_ArchivedPlanCleanup.cs (+Designer, snapshot unchanged) — create via `dotnet ef migrations add ArchivedPlanCleanup` and then add the `Sql` call
- [S1] backend/tests/Planner.Domain.Tests/PlanCheckDateTests.cs — change; backend/tests/Planner.IntegrationTests/PlanCheckTests.cs — change; PlatformArchiveTests.cs — create (pattern: `BalanceAdjustmentTests.cs`)
- [S2] backend/src/Planner.Domain/LivingCost/PaydayPeriod.cs — create — pure (pattern: `Domain/Plans/PlanCheckDate.cs`)
- [S2] backend/src/Planner.Domain/LivingCost/LivingCostCalculator.cs — create — pure pacing/estimasi/peringatan from plain inputs (pattern: `Domain/Calculation/StatusRencanaCalculator.cs`)
- [S2] backend/src/Planner.Application/LivingCost/LivingCostContracts.cs, LivingCostService.cs — create — loads settings, plans, transactions by date range, bills, savings, Proyeksi engine (`CashflowInputLoader` as `DashboardService` does) (pattern: `Application/Dashboard/DashboardService.cs:25-64`)
- [S2] backend/src/Planner.Api/Endpoints/LivingCostEndpoints.cs — create + register where `SavingsEndpoints` is registered (pattern: `Api/Endpoints/SavingsEndpoints.cs:14`)
- [S2] backend/tests/Planner.Domain.Tests/PaydayPeriodTests.cs, LivingCostCalculatorTests.cs — create; backend/tests/Planner.IntegrationTests/LivingCostTests.cs — create; UserScopingTests.cs — change
### Frontend
- [S3] frontend/src/components/ui/round-check.tsx — create — `RoundCheck` (pattern: `components/ui/icon-button.tsx`)
- [S3] frontend/src/components/ui/status-popover.tsx — create — tooltip on hover/focus (`(hover: hover)`), popover on tap; Esc/outside-click closes (pattern: `components/ui/picker-surface.tsx`)
- [S3] frontend/src/components/rencana/plan-cell-status.tsx — change — replace checkbox+chip with the status circle (`RoundCheck` variant `status`) + `StatusPopover` content
- [S3] frontend/src/components/rencana/inline-amount-input.tsx — create — shared inline editor (Interfaces); parse with the MoneyField helper (`components/ui/money-field.tsx`)
- [S3] frontend/src/components/rencana/plan-grid.tsx — change — `Cell` (`:20`): circle left of the amount; inline edit when editable; modal otherwise; touch tap → popover with "Ubah" button
- [S3] native checkbox → `RoundCheck`: components/platform/platform-list.tsx:53, rencana/copy-month-sheet.tsx:64, rencana/fill-sheet.tsx:99, simulation/apply-sheet.tsx:75, simulation/scenario-form.tsx:45,:178, dashboard bills checklist (bills-card.tsx / paid-bills.tsx — whichever renders the toggle)
- [S3] frontend/src/no-native-controls.test.ts — change — also forbid `type="checkbox"`
- [S3] tests: components/ui/round-check.test.tsx — create; rencana/plan-check.test.tsx — change; rencana/inline-edit.test.tsx — create
- [S4] frontend/src/components/savings/savings-view.tsx — change — dashed tile `rounded-2xl border-2 border-dashed` + `Plus` icon, label "Tambah setor/tarik"; delete savings-entry-sheet.tsx if unused
- [S4] frontend/src/components/savings/savings-entry-inline.tsx — create — SegmentedControl Setor/Tarik, DatePicker (default today), MoneyField, keterangan, Simpan/Batal (reuse fields from `savings-entry-sheet.tsx`)
- [S4] frontend/src/components/rencana/savings-plan-row.tsx — change — `InlineAmountInput` + `useSetSavingsPlan`; keep the sheet only for "Isi beberapa bulan"
- [S4] frontend/src/components/platform/platform-list.tsx — change — confirm before archive (pattern: uncheck confirm in `plan-cell-status.tsx`)
- [S4] tests: savings/savings.test.tsx — change; rencana/savings-plan-row.test.tsx — create; platform/platform-list.test.tsx — change
- [S5] frontend/src/lib/api/living-cost.ts — create — types = API contract, `useLivingCost` (pattern: `lib/api/savings.ts:24`)
- [S5] frontend/src/lib/api/query-keys.ts — change — `livingCost`; add `"living-cost"` to `invalidateMoney`
- [S5] frontend/src/mocks/handlers/living-cost.ts, mocks/fixtures-living-cost.ts — create (contract example + null variant); mocks/handlers/index.ts — change
- [S5] frontend/src/components/dashboard/living-pacing-card.tsx, living-estimate-card.tsx — create (pattern: `bills-gauge-card.tsx`); dashboard-view.tsx — change (cards after StatusRencana card; warnings added to the existing warning list)
- [S5] frontend/src/components/rencana/rencana-view.tsx, plan-grid.tsx — change — yellow `AlertTriangle` in the month header for months in `peringatan` + tooltip (reuse `StatusPopover`)
- [S5] tests: dashboard/living-cost-cards.test.tsx — create; rencana/living-warning.test.tsx — create

## Interfaces
- [S1] `PlanCheckDate.For(YearMonth bulan, DateOnly today, Jenis jenis, int? tanggalJatuhTempo, int tanggalBatasGaji) : DateOnly`. Pemasukan → date(bulan−1, clamp(tanggalJatuhTempo ?? tanggalBatasGaji, 1, daysIn(bulan−1))). Other jenis → old rule.
- [S1] `ArchivedPlanCleanupSql.Sql : string` (Infrastructure, public; used by the migration and the integration test).
- [S2] `PaydayPeriod.For(YearMonth bulan, int tanggalBatasGaji) : (DateOnly Mulai, DateOnly Selesai)`; `PaydayPeriod.MonthOf(DateOnly date, int tanggalBatasGaji) : YearMonth`.
- [S2] `LivingCostResponse(Guid? DailyPlatformId, LivingPacingDto? Pacing, LivingEstimasiDto? Estimasi, IReadOnlyList<LivingPeringatanDto> Peringatan)` — field names exactly as in the JSON. `enum LivingTren { Naik, Turun, Stabil }`.
- [S3] `RoundCheck({ checked: boolean; onCheckedChange?: (v: boolean) => void; label: string; disabled?: boolean; tone?: "default" | "belum" | "sebagian" | "penuh"; size?: "sm" | "md" })`. `<button role="checkbox" aria-checked>` when `onCheckedChange` is set, otherwise `role="img"` with `aria-label`. Space/Enter toggle. Hit area ≥ 32px (44px on touch).
- [S3] `InlineAmountInput({ initial: number | null; label: string; onSave: (nominal: number) => Promise<void>; onCancel: () => void })`. Empty input = 0 (clears). Rejects negatives and non-integers inline with "Nominal tidak valid". Shows a server error inline and stays open.
- [S3] Tone mapping: `belum` → `belum`; `sebagian` → `sebagian` (orange, `--warning`); `lunas | diterima | disetor | lebih` → `penuh` (green, `--success`). Use the existing theme tokens for dark/light.
- [S3] Editable cell: `!dailyLink && (!cell || (!cell.locked && cell.loanIds.length === 0))`.
- [S5] `useLivingCost(from?: Month, to?: Month)`; key `queryKeys.livingCost(from, to)` = `["living-cost", from ?? null, to ?? null]`. Dashboard calls it without arguments; Rencana calls it with the grid range.

## Copy (final)
- Tooltip/popover: `{Status}` · `Rencana Rp x` · `Realisasi Rp y` · `Sisa Rp z` · `Lebih Rp w`. Touch popover button: "Ubah".
- Archive confirm: title "Arsipkan {nama}?" body "Rencana bulan ini dan ke depan yang belum ada realisasinya akan dihapus. Histori bulan lalu tetap ada di Ringkasan." buttons "Arsipkan" / "Batal".
- Pacing card "Biaya hidup": "Periode {25 Nov – 24 Des}", "Jatah per hari", "Jatah per minggu", "Terpakai", "Seharusnya sampai hari ini", "Sisa jatah per hari ({n} hari lagi)", when `dibatasiSaldo`: "Dibatasi saldo tersedia setelah tagihan", "Perkiraan saldo akhir periode". No daily platform: "Atur platform Daily Budget di Pengaturan untuk melihat pacing." `rencana = 0`: "Belum ada rencana biaya hidup bulan ini."
- Estimasi card "Estimasi biaya hidup": "Rata-rata {n} bulan terakhir", tren "Naik"/"Turun"/"Stabil", "vs rencana bulan ini". `estimasi = null`: "Belum cukup data biaya hidup."
- Warning: "Sisa untuk hidup {Bulan} Rp x, kurang Rp y dari estimasi biaya hidup."
- Savings tile: "Tambah setor/tarik"; buttons "Simpan" / "Batal".

## Tests
- [S1] PlanCheckDateTests.Pemasukan_UsesSettingsPaydayInPreviousMonth — For(2026-12, 2026-12-03, Pemasukan, null, 25) == 2026-11-25
- [S1] PlanCheckDateTests.Pemasukan_PlatformDueDayWins — due 28 → 2026-11-28
- [S1] PlanCheckDateTests.Pemasukan_ClampsToShortMonth — For(2027-03, 2027-03-10, Pemasukan, null, 31) == 2027-02-28
- [S1] PlanCheckDateTests.PemasukanTambahanAndExpense_Unchanged — current month → today; past month with due 10 → day 10 of that month
- [S1] PlanCheckTests.CheckGaji_TransactionDatedOnPayday — POST check Dec gaji (today 2026-12-03, batas 25) → transaction `tanggal 2026-11-25`, `bulanAnggaran 2026-12`
- [S1] PlatformArchiveTests.Archive_DeletesCurrentAndFutureWithoutRealisasi — plans Nov/Dec/Jan, no tx → after archive only Nov remains
- [S1] PlatformArchiveTests.Archive_KeepsMonthWithRealisasi — Dec has a transaction → Dec plan kept, Jan deleted
- [S1] PlatformArchiveTests.Archive_RejectsWhenLoanItemsAhead — 409 `PLATFORM_IN_USE`; `isActive` still true; plan count unchanged
- [S1] PlatformArchiveTests.Grid_HidesArchivedRows — archived platform with a kept Dec cell is absent from `groups[*].platforms`; summary `keluar` for Dec still includes it
- [S1] PlatformArchiveTests.Unarchive_DoesNotRestorePlans — after archive+unarchive, Jan plan absent
- [S1] PlatformArchiveTests.CleanupSql_RemovesLegacyArchivedPlans — seed user A's archived platform (IsActive=false) with manual Nov/Dec/Jan plans + a Dec tx + a loan-derived Feb item, and user B's **active** platform with Dec/Jan plans; execute `ArchivedPlanCleanupSql.Sql` with the DB date in Dec 2026 (the SQL uses `now()`, so assert relative to the real current month if TestClock can't drive it) → A keeps Nov, Dec and the loan Feb item, loses Jan; B is untouched
- [S2] PaydayPeriodTests.For_Dec_Batas25 — (2026-11-25, 2026-12-24); `MonthOf(2026-12-26, 25) == 2027-01`; batas 31, M=2027-03 → Mulai 2027-02-28, Selesai 2027-03-30
- [S2] LivingCostCalculatorTests.Pacing_GoldenCase — inputs: today 2026-12-03, batas 25, rencana 3,000,000, terpakai 1,200,000, saldo 5,000,000, tagihan 4,000,000, setoranBelum 0 → every pacing number in the contract example
- [S2] LivingCostCalculatorTests.Pacing_Overspent — terpakai 3,200,000 → sisaJatah −200,000, both per-day values 0, dibatasiSaldo false when saldoTersedia ≥ 0
- [S2] LivingCostCalculatorTests.Estimasi_GoldenCase — 2.6M/3.1M/2.9M → rataRata 2,866,667, tren naik
- [S2] LivingCostCalculatorTests.Estimasi_PartialHistory — first tx inside the Nov period → jumlahBulan 1, rataRata = Nov realisasi, tren stabil; no tx at all → null
- [S2] LivingCostCalculatorTests.Peringatan_GoldenCase — Jan masuk 10M, keluar 7.5M incl. daily 3M, mutasi 3M → one item, kurang 366,667; a month with sisaUntukHidup == rataRata → no item
- [S2] LivingCostTests.Terpakai_ByDateNotBulanAnggaran — daily tx on 2026-11-26 (bulanAnggaran Nov) counts in Dec `terpakai`; tx on 2026-11-24 doesn't
- [S2] LivingCostTests.NoDailyPlatform — 200 `{dailyPlatformId:null,pacing:null,estimasi:null,peringatan:[]}`
- [S2] LivingCostTests.InvalidRange — `to < from` → 400 `VALIDATION_FAILED` `errors.to`
- [S2] UserScopingTests — user B's daily transactions don't affect user A's `terpakai`
- [S3] round-check.test — Space toggles and calls `onCheckedChange(true)`; `aria-checked` reflects `checked`; read-only variant has no button role
- [S3] plan-check.test — `sebagian` cell renders the orange tone; clicking the circle calls POST `/api/plans/checks`; hover/focus shows "Rencana Rp …", "Realisasi Rp …", "Sisa Rp …"
- [S3] inline-edit.test — empty cell: type 1500000 + Enter → PUT `/api/plans/cell` `{nominal:1500000}` without `catatan`; Esc → no request; manual cell cleared + Enter → `{nominal:0}`; locked cell click opens the sheet; daily row opens the daily modal
- [S3] no-native-controls.test — fails on any `type="checkbox"` in `src/**/*.tsx`
- [S4] savings.test — tile click shows the form, no dialog role; Tarik over balance shows the `SAVINGS_INSUFFICIENT` detail inline; Batal collapses the form back to the tile
- [S4] savings-plan-row.test — inline Enter → PUT `/api/savings/plan` `{bulan, nominal}`; empty → nominal 0
- [S4] platform-list.test — archive shows the confirm text; "Batal" sends no request
- [S5] living-cost-cards.test — fixture renders "Rp100.000" jatah per hari, the "Dibatasi saldo" note, rata-rata "Rp2.866.667"; null fixture renders the "Atur platform Daily Budget…" copy
- [S5] living-warning.test — the Rencana header for 2027-01 shows the warning icon with "kurang Rp366.667"; other months show none

## Review focus
- RF-1 [S1] Clearing: `PUT /api/savings/plan` with `nominal 0` must remove the plan (the inline Tabungan row relies on it) → add test `SavingsTests.PutPlanZero_Clears` and implement it if it currently 400s.
- RF-2 [S2] Payday period vs `BulanAnggaran`: daily entries between payday and month end belong to the previous `BulanAnggaran`, but to the next pacing period → test `Terpakai_ByDateNotBulanAnggaran`.
- RF-3 [S1] Records that predate the change: archived platforms with loan items ahead keep those loan items (the migration removes only their manual items from the current month on), are hidden in the grid, and still counted in the footer → test `CleanupSql_RemovesLegacyArchivedPlans` asserts loan items survive.
- RF-4 [S1] The cleanup SQL runs without the per-user query filter. It must only touch rows of archived platforms and join on `platform_id` (each platform has one owner) → the same test seeds an active platform of another user and asserts it's untouched.
- RF-5 [S3] Cell "A or B": editable cell (inline) vs locked/daily (sheet/modal) — both branches pinned in `inline-edit.test`.

## Decisions & assumptions
- D1 (Point 4, minimal): the engine and `/api/dashboard` are **unchanged**. The current-month Proyeksi point is a period-end value, and spending the whole remaining jatah by then is correct. No "now" figure in the app subtracts the remaining jatah. The pacing card shows `saldoSekarang` → `saldoTersedia` → `proyeksiAkhirPeriode`, labelled with the period end date. ⚠ If the user meant the Dashboard projection chart should change, that is a follow-up (non-blocking).
- D2 Pacing uses `settings.TanggalBatasGaji` only (not the gaji platform's due day). Terpakai and estimasi are by transaction **date** within the payday period. Grid/Summary realisasi stays by `BulanAnggaran`.
- D3 Bills and `setoranBelum` use the current **calendar** month (existing bill semantics), while the pacing period is payday-based. This is an accepted approximation.
- D4 AC-4 with the existing guard (no checks for months > CurrentMonth) means the payday date is always in the past. Checking next month's gaji on payday (e.g. Jan gaji on 25 Dec) stays blocked. Open question (non-blocking): allow checking `pemasukan` for CurrentMonth+1 once today ≥ payday? Recommendation: yes, in a later iteration.
- D5 Archive with loan items ahead → 409 instead of deleting loan-derived plans (keeps the loan schedule consistent).
- D6 Estimasi constants: 3 periods, trend threshold 5%, rounding half away from zero. Per-day/per-week amounts are floored (conservative).
- D7 Touch: tap on the amount → popover (info + check + "Ubah"). Desktop: click on the amount → inline edit; hover/focus → tooltip. Months > current: no circle; tap goes straight to edit.
- D8 Inline edit never sends `catatan` (it preserves the existing note). Notes remain editable in the sheet.
