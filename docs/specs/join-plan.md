# Join Plan (tabungan bersama)

Size: Large · Spec in English with Indonesian domain terms. All user-facing copy is final Bahasa Indonesia. Source: PO output 2026-12-03 (decisions + AC-1..AC-21), treated as final.

## Repo context
- Conventions in `docs/specs/realisasi-tabungan.md` § Repo context apply unchanged (clean architecture, snake_case DB + enums, `DomainException`/`ErrorCodes`/`ErrorCatalog` in `Planner.Domain/Common/ErrorCodes.cs`, `QueryParsing.Invalid`, `.WithValidation<T>()`, `NotFoundException`, integer Rupiah `long`, `YearMonth` `"2026-12"`, dates `"yyyy-MM-dd"`, MSW mocks, no native controls). Don't re-explore.
- **First cross-user data.** Every existing entity is `IUserOwned` with `HasQueryFilter(e => e.UserId == CurrentUserId)` registered in `Infrastructure/Persistence/AppDbContext.cs:76-92`. `User` (`Domain/Entities/User.cs`: `Id, Email, Name, ...`) has no filter.
- Concurrency pattern: `IAppDbContext.LockSavingsAsync` = `pg_advisory_xact_lock(hashtextextended('savings:{userId}', 0))` inside a DB transaction (`AppDbContext.cs:96`, interface `Application/Abstractions/Abstractions.cs:74`, used in `Application/Savings/SavingsService.cs:64`).
- Savings feature to mirror: `Application/Savings/{SavingsContracts,SavingsService,SavingsLedger}.cs`, `Api/Endpoints/SavingsEndpoints.cs`, engine `Domain/Calculation/{CashflowInput,CashflowResult,CashflowEngine}.cs` (savings loop at `CashflowEngine.cs:150-160`, result at `:198`), loader `Application/Calculation/CashflowInputLoader.cs:62-92`, recorded saldo `Application/Calculation/RecordedBalanceCalculator.cs:23-26`, dashboard `DashboardContracts.cs:28` (`DashboardTabungan`), summary `SummaryContracts.cs:22-24`, AI export `Application/Export/AiMarkdownExporter.cs:266` (`AppendTabunganAsync`), backup `Infrastructure/Export/BackupExporter.cs:35`.
- Auth: fallback policy = authenticated (`Program.cs:55`) → 401 `UNAUTHENTICATED` everywhere unless `AllowAnonymous`. Rate limiter is global and runs **before** authentication (`Program.cs:135-136`), so per-user limits must be done in an endpoint filter (see S2). `ClientIpResolver` singleton + `ClientIpResolver.RateLimitKey(ip)` (`Program.cs:76`). `ProblemWriter.WriteAsync(ctx, code, detail, ext)` + `ProblemWriter.RetryAfterKey` (`Program.cs:86-101`). `GET /api/auth/me` → `{ user: { id, email, name }, sessionId }`. Name rule at registration: ≤ 100 chars (`Application/Auth/AuthValidators.cs:48`). Platform colour rule: `^#[0-9A-Fa-f]{6}$` "Warna harus berformat #RRGGBB." (`Application/Platforms/PlatformContracts.cs:38`).
- Frontend: Next 16, `src/proxy.ts` already redirects unauthenticated requests to `/login?next=<path+search>`; `login-form.tsx:14` `safeNext()` honours it; `daftar/register-form.tsx` ignores `next` and its "Masuk" links (`:54`, `:97`) drop it. Hooks pattern `src/lib/api/savings.ts` (useQuery/useMutation + `invalidateMoney`), keys `src/lib/api/query-keys.ts`, `useMe()` in `lib/api/auth.ts:23`. Inline "+" tile pattern `components/savings/savings-view.tsx:54-60` + `savings-entry-inline.tsx`. UI kit: `RoundCheck`, `SegmentedControl`, `MoneyField`, `DatePicker`, `Badge`, `Card`, `StatePanel`, `Sheet` (don't use Sheet/modals here). Nav `components/shell/nav-items.ts:14` (`MORE_NAV`). MSW `src/mocks/server.ts` (`server`), `handlers/index.ts`.
- No QR library in `frontend/package.json` → no QR code (decision D9).
- **Commands**
  - Backend build: `cd backend && dotnet build Planner.slnx` (TreatWarningsAsErrors).
  - Backend tests — `dotnet test` reports 0 tests on this machine (xUnit v3 + MTP runner in `global.json`). Run the built test assemblies directly (verified: `dotnet exec` on the domain DLL runs and reports):
    - `cd backend && dotnet exec tests/Planner.Domain.Tests/bin/Debug/net10.0/Planner.Domain.Tests.dll`
    - `cd backend && dotnet exec tests/Planner.IntegrationTests/bin/Debug/net10.0/Planner.IntegrationTests.dll` (needs Docker; Testcontainers Postgres)
    - Filter: append `-class "*JoinPlan*"` or `-method "*Concurrent*"`. Always `dotnet build Planner.slnx` first.
  - Migration: `cd backend && dotnet ef migrations add JoinPlan -p src/Planner.Infrastructure -s src/Planner.Api`.
  - Frontend: `cd frontend && npm test && npm run typecheck && npm run lint`.

## Requirement
Stories: S1 create goal + deposit/withdraw · S2 owner invites via link/code · S3 owner manages members/plan; member leaves.
PO decisions: owner can't leave, only delete · member leaves any time, balance returned as system `tarik` dated today (WIB) · entries not editable, only own manual entries deletable, only if no running balance goes negative; system entries not deletable · removed member rejoins only with a valid code; UI suggests regenerating · display name = live `User.Name`; if empty, create/join asks and saves it; never email · delete plan = soft delete; members' entries stay in their own history · engine `joinPlan`, `totalAset = saldo utama + tabungan + joinPlan`, entries count in every mode · code 6 chars, alphabet without 0/O/1/I/L, case-insensitive, CSPRNG, one active code per plan · no deployment flag · backup/AI export: own entries + plan names only.
- AC-1 Create: name 1–60, target > 0, optional date ≥ today, emoji/colour. Invalid → 400 field errors.
- AC-2 Ani saldo utama 10.000.000 deposits 1.500.000 → saldo utama 8.500.000, joinPlan 1.500.000, Total aset 10.000.000.
- AC-3 Budi deposits 2.000.000 toward target 5.000.000 → progress 3.500.000 (70%, floored). Above target allowed → "Tercapai".
- AC-4 Withdraw 2.000.000 with balance 1.500.000 → 422 `JOIN_PLAN_INSUFFICIENT`. Concurrent withdrawals never push balance < 0.
- AC-5 Double submit creates one entry.
- AC-6 Owner creates invite → `/gabung/XXXXXX` + code, expires +7 days. Regenerate invalidates old; deactivate makes join fail.
- AC-7 Logged-out user opens link → login/daftar → returns to preview.
- AC-8 Preview shows only goal name, emoji, inviter display name (no amounts). "Gabung" adds member; idempotent.
- AC-9 Invalid/expired/deactivated/deleted-plan code → one identical generic error.
- AC-10 Join when 20 members exist → 409 `JOIN_PLAN_FULL`.
- AC-11 Owner removes Budi → Budi gets system `tarik` 2.000.000, his saldo utama +2.000.000; plan total 1.500.000 (30%); Budi's entries stay, member shown with "Keluar" badge.
- AC-12 Leave / delete plan returns each member's balance like AC-11.
- AC-13 Detail: total, each member's contribution, deposit history; never another member's email, userId, or other data.
- AC-14 Non-member requesting plan/member/entry by id → 404. · AC-15 Member calling owner action → 403. · AC-16 Unauthenticated → 401.
- AC-17 Withdraw / entry delete never accept a target userId; act only on caller's share.
- AC-18 Join + preview limited to 10 attempts / 15 min per user and per IP → 429.
- AC-19 Empty states: "Belum ada Join Plan" + "+" tile; no deposits → 0%; server error keeps form input.
- AC-20 Copy Bahasa Indonesia; inline forms, no modals, no native select/checkbox; dark + light.
- AC-21 User with no Join Plan → engine outputs identical to today.

## Slices
- S1 BE core — tables + migration, `JoinPlanAccess`, plan CRUD, entries (setor/tarik/delete), leave, remove member, delete plan, engine/loader/recorded saldo, dashboard/summary/grid figures — AC-1..5, AC-10 (cap check helper), AC-11..17, AC-21. Owner `be-1`.
- S2 BE invites — invite create/regenerate/deactivate/get, preview + join by code, rate limiter filter, display-name capture on join, backup.json + AI markdown — AC-6, AC-8, AC-9, AC-10, AC-18, export decision. Owner `be-1`. **Depends on S1** (entities, `JoinPlanAccess`, lock).
- S3 FE Join Plan pages — `lib/api/join-plans.ts` (all join-plan hooks incl. invite), list `/join-plan` (+ tile create, "Punya kode?" field, riwayat), detail `/join-plan/[id]` (progress, entry inline form, members, history, owner edit/delete, member leave, invite panel with copy-link + WhatsApp), nav, MSW handlers — AC-1, AC-3, AC-4, AC-5 (FE), AC-6 (FE), AC-11..13, AC-19, AC-20. Owner `fe-1`.
- S4 FE join flow + totals — `/gabung/[code]` page + `lib/api/gabung.ts`, `next` preserved through login ↔ daftar, Join Plan figure in Dashboard / Summary / Rencana footer — AC-2 (FE), AC-7, AC-8, AC-9 (FE), AC-18 (FE), AC-20. Owner `fe-2`. Disjoint files from S3.
- Order: round 1 [S1 ∥ S3 ∥ S4] → round 2 [S2]. FE builds against the mocks below.

## API contract
All endpoints: session cookie; unauthenticated → 401 `UNAUTHENTICATED` (fallback policy). JSON camelCase, enums snake_case. Money = integer Rupiah. Mutating requests carry the existing CSRF header (handled by `apiFetch`).

### Authorization rule (every `/api/join-plans/{id}/…` endpoint, evaluated in this order)
1. Not logged in → 401.
2. Body validation (`.WithValidation`) → 400 (runs before the membership check; reveals nothing about the plan).
3. Plan missing, `deleted_at` not null, or caller has **no active** membership (never joined, left, removed) → 404 `NOT_FOUND` "Data tidak ditemukan.".
4. Owner-only action called by a member → 403 `JOIN_PLAN_FORBIDDEN` "Hanya pemilik Join Plan yang bisa melakukan ini.".
5. Ids in the path that don't belong to this plan (memberId, entryId), or an entry that isn't the caller's own → 404.
No endpoint accepts a userId. Member identity in responses = `memberId` (join_plan_members.id). Public fields of another member: display name (`User.Name`, live) and amounts only.

### New error codes (ErrorCatalog)
| code | status | title |
|---|---|---|
| JOIN_PLAN_FORBIDDEN | 403 | Hanya untuk pemilik Join Plan |
| JOIN_PLAN_INSUFFICIENT | 422 | Saldo Join Plan tidak cukup |
| JOIN_PLAN_BALANCE_NEGATIVE | 409 | Saldo Join Plan akan minus |
| JOIN_PLAN_ENTRY_SYSTEM | 409 | Catatan sistem tidak bisa dihapus |
| JOIN_PLAN_OWNER_CANNOT_LEAVE | 409 | Pemilik tidak bisa keluar |
| JOIN_PLAN_FULL | 409 | Join Plan sudah penuh |
| JOIN_PLAN_INVITE_INVALID | 404 | Kode undangan tidak berlaku |
| JOIN_PLAN_RATE_LIMITED | 429 | Terlalu banyak percobaan |

### Shared DTOs
```json
// JoinPlanSummary (list item)
{ "id": "0193…", "nama": "Liburan Bali", "emoji": "🏝️", "warna": "#22C55E",
  "target": 5000000, "targetTanggal": "2027-06-30", "total": 3500000, "persen": 70, "tercapai": false,
  "saldoSaya": 1500000, "peranSaya": "pemilik", "jumlahAnggota": 2 }
```
- `total` = Σ(setor) − Σ(tarik) over **all** entries of the plan (= Σ active members' balances; former members are 0 after their return entry). `persen` = `floor(total * 100 / target)` (integer, may exceed 100; 0 when total ≤ 0). `tercapai` = `total >= target`. `peranSaya`: `pemilik | anggota`. `jumlahAnggota` = active members incl. owner.

### GET /api/join-plans  [S1]
- Auth: any logged-in user; returns only plans where caller has an active membership + own history.
- 200:
```json
{ "aktif": [ /* JoinPlanSummary[], ordered by joinedAt desc */ ],
  "riwayat": [ { "nama": "Motor baru", "emoji": "🏍️", "status": "dikeluarkan", "berakhir": "2026-12-03",
                 "totalSetor": 2000000, "totalTarik": 2000000 } ],
  "maksAnggota": 20 }
```
- `riwayat`: caller's ended memberships (`status` ∈ `keluar | dikeluarkan | rencana_dihapus`, newest `berakhir` first, `berakhir` = WIB date of `left_at`) that have ≥ 1 own entry; totals over caller's own entries of that membership. No plan id (the plan is no longer accessible).

### POST /api/join-plans  [S1]
- Body `{ "nama": "Liburan Bali", "target": 5000000, "targetTanggal": "2027-06-30"|null, "emoji": "🏝️"|null, "warna": "#22C55E"|null, "namaTampilan": "Ani"|null }`
- Validation → 400 `VALIDATION_FAILED` `errors{field:[msg]}`:
  | field | rule | message |
  |---|---|---|
  | nama | required, trimmed length 1–60 | "Nama wajib diisi." / "Nama maksimal 60 karakter." |
  | nama | no hidden chars (`TextSafety.ContainsHidden`) | "Nama berisi karakter tak terlihat." |
  | target | required, 1..`PlanRules.MaxNominal` | "Target harus antara 1 dan 1.000.000.000.000." |
  | targetTanggal | optional; ≥ `clock.Today` (service, `QueryParsing.Invalid`) | "Tanggal target tidak boleh sebelum hari ini." |
  | emoji | optional; ≤ 16 UTF-16 units; no `char.IsControl`, no letters/digits (ZWJ/VS16 allowed — do **not** use TextSafety here) | "Emoji tidak valid." |
  | warna | optional; `^#[0-9A-Fa-f]{6}$` | "Warna harus berformat #RRGGBB." |
  | namaTampilan | required only when caller's `User.Name.Trim()` is empty (service); trimmed 1–100, no hidden chars; saved to `User.Name`. Ignored when the name is already set | "Nama tampilan wajib diisi." / "Nama maksimal 100 karakter." |
- Effect (one tx): insert plan (`nama` trimmed, `emoji`/`warna` null when blank) + owner member (`peran pemilik`, `status aktif`).
- 201 `Location: /api/join-plans/{id}` → `JoinPlanDetail` (below).

### GET /api/join-plans/{id}  [S1]
- Auth: active member (rule above).
- 200 `JoinPlanDetail`:
```json
{ "id": "0193…", "nama": "Liburan Bali", "emoji": "🏝️", "warna": "#22C55E",
  "target": 5000000, "targetTanggal": "2027-06-30", "total": 1500000, "persen": 30, "tercapai": false,
  "saldoSaya": 1500000, "peranSaya": "pemilik", "memberIdSaya": "0193…m1", "jumlahAnggota": 1, "maksAnggota": 20,
  "anggota": [
    { "id": "0193…m1", "nama": "Ani", "peran": "pemilik", "status": "aktif", "saldo": 1500000,
      "totalSetor": 1500000, "totalTarik": 0, "bergabung": "2026-12-01", "saya": true },
    { "id": "0193…m2", "nama": "Budi", "peran": "anggota", "status": "dikeluarkan", "saldo": 0,
      "totalSetor": 2000000, "totalTarik": 2000000, "bergabung": "2026-12-02", "saya": false } ],
  "riwayat": [
    { "id": "0193…e3", "memberId": "0193…m2", "nama": "Budi", "tipe": "tarik", "nominal": 2000000,
      "tanggal": "2026-12-03", "keterangan": null, "sistem": true, "milikSaya": false, "bisaDihapus": false,
      "createdAt": "2026-12-03T10:00:00+07:00" },
    { "id": "0193…e1", "memberId": "0193…m1", "nama": "Ani", "tipe": "setor", "nominal": 1500000,
      "tanggal": "2026-12-01", "keterangan": "Gaji Desember", "sistem": false, "milikSaya": true, "bisaDihapus": true,
      "createdAt": "2026-12-01T09:00:00+07:00" } ] }
```
- `anggota`: active members + ended members that have ≥ 1 entry in this plan; order: owner first, then active by `bergabung`, then ended. `status`: `aktif | keluar | dikeluarkan`. `saldo` = member's Σsetor − Σtarik.
- `riwayat`: all entries of the plan, newest first (`createdAt desc, id desc`), no pagination. `keterangan` is returned **only** when `milikSaya`; otherwise `null`. `sistem` entries have server keterangan (see effects) but it is likewise hidden from others. `bisaDihapus` = `milikSaya && !sistem` (negative-balance check happens on delete).
- Response contains no `userId`, `email`, `ownerUserId`.

### PUT /api/join-plans/{id}  [S1] — owner only
- Body: same as create minus `namaTampilan`. Same validation, except `targetTanggal` ≥ today only when it differs from the stored value. Target below current total allowed (→ `tercapai`).
- 200 → `JoinPlanDetail`. Errors: 400, 403, 404.

### DELETE /api/join-plans/{id}  [S1] — owner only
- Effect (one tx, plan lock): for each active member with saldo > 0 insert system entry `{userId: member.UserId, memberId, tipe: tarik, nominal: saldo, tanggal: today, bulanAnggaran: month(today), keterangan: "Dikembalikan: Join Plan dihapus", sistem: true}`; set every active member `status = rencana_dihapus, left_at = now`; revoke the active invite (`revoked_at = now`); set `deleted_at = now`.
- 204. Errors: 403, 404 (also when already deleted).

### POST /api/join-plans/{id}/entries  [S1]
- Body `{ "tipe": "setor"|"tarik", "nominal": 1500000, "keterangan": "…"|null, "idempotencyKey": "uuid" }`. No `tanggal`: entries are always dated `clock.Today` (WIB), `bulanAnggaran = YearMonth.From(today)` (D3).
- Validation 400: tipe required "Jenis wajib dipilih."; nominal required, 1..`PlanRules.MaxNominal` "Nominal harus antara 1 dan 1.000.000.000.000."; keterangan ≤ 200 + no hidden chars ("Keterangan maksimal 200 karakter." / "Keterangan berisi karakter tak terlihat."); idempotencyKey required, non-empty GUID "Permintaan tidak valid. Muat ulang halaman.".
- Effect (one tx): `LockJoinPlanAsync(id)` → `RequireMemberAsync` (re-checked under the lock) → if an own entry with this `idempotencyKey` exists → return it with **200** (no insert; payload of the retry is ignored). Else for `tarik`: `saldoSaya` < nominal → 422. Insert entry (`sistem false`). A `DbUpdateException` 23505 on `(user_id, idempotency_key)` → re-read and return the existing entry with 200.
- 201 → entry DTO (riwayat item shape, `milikSaya true`).
- Errors:
  | status | code | when | detail |
  |---|---|---|---|
  | 404 | NOT_FOUND | rule above | "Data tidak ditemukan." |
  | 422 | JOIN_PLAN_INSUFFICIENT | tarik > saldoSaya | "Saldo kamu di Join Plan ini tidak cukup. Maksimal penarikan Rp1.500.000." + ext `saldoTersedia: 1500000` (format via `MarkdownFormat.Rupiah`) |

### DELETE /api/join-plans/{id}/entries/{entryId}  [S1]
- Entry lookup uses the user query filter (own entries only) AND `entry.JoinPlanId == id` AND `entry.MemberId == caller's active member id` → else 404 (another member's entry, an entry of an ended membership, or wrong plan → 404).
- Under plan lock: `sistem` → 409 `JOIN_PLAN_ENTRY_SYSTEM` "Catatan sistem tidak bisa dihapus."; removing it makes any prefix of the member's running balance (order `createdAt, id`) < 0 → 409 `JOIN_PLAN_BALANCE_NEGATIVE` "Tidak bisa dihapus: saldo kamu di Join Plan ini akan minus." Nothing deleted on error.
- 204.

### POST /api/join-plans/{id}/keluar  [S1]
- Body none. Owner → 409 `JOIN_PLAN_OWNER_CANNOT_LEAVE` "Pemilik tidak bisa keluar. Hapus Join Plan jika sudah tidak dipakai.".
- Effect (plan lock): saldo > 0 → system tarik `keterangan "Dikembalikan saat keluar"`; member `status keluar, left_at now`.
- 200 `{ "dikembalikan": 2000000 }`.

### DELETE /api/join-plans/{id}/members/{memberId}  [S1] — owner only
- `memberId` must be an **active** member of this plan → else 404. `memberId` = owner's own → 409 `JOIN_PLAN_OWNER_CANNOT_LEAVE`.
- Effect (plan lock): system tarik for that member's saldo (`userId` = removed member's user, `keterangan "Dikembalikan: dikeluarkan pemilik"`); `status dikeluarkan, left_at now`. Active invite untouched (UI suggests regenerating).
- 200 `{ "dikembalikan": 2000000 }`.

### GET /api/join-plans/{id}/invite  [S2] — owner only
- 200 `{ "undangan": { "kode": "K7MPQ2", "path": "/gabung/K7MPQ2", "kedaluwarsa": "2026-12-10T10:00:00+07:00", "dibuat": "2026-12-03T10:00:00+07:00" } }` or `{ "undangan": null }` when no active invite (none, revoked, or expired).

### POST /api/join-plans/{id}/invite  [S2] — owner only
- Body none. Effect (plan lock): revoke the current non-revoked invite (`revoked_at = now`), insert new `{kode: JoinCode.Generate(), expires_at: now + 7 days}`; on unique violation of `kode` retry up to 5 times, then 500.
- 201 → `{ "undangan": {…} }` (same shape). Errors 403/404.

### DELETE /api/join-plans/{id}/invite  [S2] — owner only
- Revokes the active invite. 204 (also when none — idempotent). Errors 403/404.

### GET /api/gabung/{kode}  [S2] — any logged-in user, rate limited
- `kode` normalised: trim + `ToUpperInvariant()`. Valid ⇔ matches `^[23456789ABCDEFGHJKMNPQRSTUVWXYZ]{6}$` AND invite `revoked_at IS NULL AND expires_at > now` AND plan `deleted_at IS NULL`.
- 200 `{ "nama": "Liburan Bali", "emoji": "🏝️", "warna": "#22C55E", "pengundang": "Ani", "sudahBergabung": false, "joinPlanId": null }`. `pengundang` = owner's live `User.Name`. `joinPlanId` non-null only when `sudahBergabung`. No amounts, no member count.
- Errors: every invalid case (malformed, unknown, expired, revoked, plan deleted) → **identical** 404 `JOIN_PLAN_INVITE_INVALID` detail "Kode undangan tidak valid atau sudah tidak berlaku." (same body apart from `traceId`/`instance`). 429 see below.

### POST /api/gabung/{kode}  [S2] — rate limited
- Body `{ "namaTampilan": "Budi"|null }` (same rule as create).
- Effect (one tx, plan lock): same validity as preview → else generic 404. Caller already active member → **200** `{ "joinPlanId": "…" }` (no change). Active members ≥ 20 → 409 `JOIN_PLAN_FULL` "Join Plan ini sudah penuh (maksimal 20 anggota).". Else save `namaTampilan` if needed, insert member (`anggota`, `aktif`; a previously removed/left user gets a **new** member row). Unique-index race (23505 on active member) → treat as already joined (200).
- 201 `{ "joinPlanId": "…" }`.

### Rate limit (S2) — AC-18
- Endpoint filter on both `/api/gabung/{kode}` routes (runs after auth, so 401 comes first). Two fixed windows, both must permit; each request consumes 1 from both: partition `user:{userId}` and `ip:{ClientIpResolver.RateLimitKey(ip)}`. Limit `JoinPlan:CodeAttemptLimit` (default 10) per 15 min. Preview and join share the budget.
- Rejected → 429 `JOIN_PLAN_RATE_LIMITED` "Terlalu banyak percobaan kode undangan. Coba lagi dalam beberapa menit." + ext `retryAfterSeconds` (via `ProblemWriter.RetryAfterKey`) + `Retry-After` header.

### Changed: GET /api/dashboard [S1]
- `tabungan` gains `saldoJoinPlan` (own net of all own Join Plan entries, any plan state). `totalAset = saldoUtama + saldoTabungan + saldoJoinPlan`. `saldoSekarang`/`saldoUtama` already come from `RecordedBalanceCalculator` → now exclude Join Plan deposits.
```json
"tabungan": { "saldoUtama": 8500000, "saldoTabungan": 0, "saldoJoinPlan": 1500000, "totalAset": 10000000, "rencanaBulanIni": 0, "setorBulanIni": 0 }
```

### Changed: GET /api/summary and GET /api/plans/grid summary rows [S1]
- Each month row appends `mutasiJoinPlan` (net to Join Plan, + = setor) and `joinPlan` (own Join Plan balance end of month); `totalAset` now = saldo + tabungan + joinPlan. Grid `Empty` rows: null like `tabungan`.

### Changed: GET /api/export/backup + AI markdown [S2]
- backup.json (snake_case like the rest of the file): `join_plan_entries: [{ "id", "join_plan_nama", "tanggal", "bulan_anggaran", "tipe", "nominal", "keterangan", "sistem", "created_at" }]` — caller's own entries only; no plan id, no member data.
- AI markdown: section `## Join Plan` after `## Tabungan`: one line per plan with own entries `- {emoji} {nama}: saldo kamu Rp{n}` then own entries inside the export window (`{tanggal} · setor/tarik Rp{n} · {keterangan}`). Section omitted entirely when the user has no Join Plan entries (keeps existing snapshots).

## Data
Migration `JoinPlan` (S1, one migration; S2 adds no schema).
| table | columns | constraints / indexes |
|---|---|---|
| `join_plans` | `id uuid pk`, `owner_user_id uuid`, `nama varchar(60)`, `target bigint`, `target_tanggal date null`, `emoji varchar(16) null`, `warna varchar(7) null`, `created_at`, `updated_at`, `deleted_at timestamptz null` | ck `target > 0`; FK owner → users CASCADE; ix `owner_user_id`. **Not** `IUserOwned`, no query filter |
| `join_plan_members` | `id uuid pk`, `join_plan_id uuid`, `user_id uuid`, `peran varchar(16)` (`pemilik`/`anggota`), `status varchar(20)` (`aktif`/`keluar`/`dikeluarkan`/`rencana_dihapus`), `joined_at timestamptz`, `left_at timestamptz null` | unique `(join_plan_id, user_id)` **WHERE status = 'aktif'**; ix `(user_id, status)`; ck `(status = 'aktif') = (left_at IS NULL)`; FKs plan/user CASCADE. Not `IUserOwned` |
| `join_plan_invites` | `id uuid pk`, `join_plan_id uuid`, `kode char(6)`, `created_by_user_id uuid`, `created_at`, `expires_at timestamptz`, `revoked_at timestamptz null` | unique `kode` **WHERE revoked_at IS NULL**; ix `join_plan_id`; FK plan CASCADE. Not `IUserOwned` |
| `join_plan_entries` | `id uuid pk`, `user_id uuid`, `join_plan_id uuid`, `member_id uuid`, `tanggal date`, `bulan_anggaran date`, `tipe varchar(10)` (`SavingsTipe` reused), `nominal bigint`, `keterangan varchar(200) null`, `sistem bool`, `idempotency_key uuid null`, `created_at` | **`IUserOwned` + query filter**; `BelongsToUser`; ck `nominal > 0`; ck first-day `bulan_anggaran`; ck `sistem OR idempotency_key IS NOT NULL`; unique `(user_id, idempotency_key)`; ix `(join_plan_id, created_at)`, `member_id`, `(user_id, tanggal)`; FKs plan/member CASCADE |
- Enums `JoinPlanPeran { Pemilik, Anggota }`, `JoinPlanMemberStatus { Aktif, Keluar, Dikeluarkan, RencanaDihapus }` registered in `ConfigureConventions` with `EnumSnakeCaseConverter` (pattern `AppDbContext.cs:66`).
- Rows are never hard-deleted by the app (soft delete for plans; members/entries kept). CASCADE only matters if a user row is ever removed.
- Existing data: no backfill; no user has Join Plan rows → engine identical (RF-4).
- Seed importer (`Infrastructure/Seeding/SeedImporter.cs`): must not touch join-plan tables (if it wipes per-user tables, leave these out — wiping own entries would corrupt other members' plan totals). Verify.
- Rollback: `Down` drops the 4 tables (shared-goal data lost; acceptable).

### Engine (S1, `CashflowEngine.Compute`)
New input `JoinPlanAwal` (net own entries with `bulan_anggaran < BulanMulaiRencana`) and `JoinPlanActuals` (month → Setor, Tarik). Identical in all three modes (no planned rows).
```
jp = JoinPlanAwal
loop i: mutJp[i] = setorJp[m] - tarikJp[m]
        running += masuk - keluar + penyesuaian - mutasi[i] - mutJp[i]; saldo[i] = running
        jp += mutJp[i]; joinPlan[i] = jp
        totalAset[i] = saldo[i] + tabungan[i] + joinPlan[i]
Sisa, Aman, Expected, Status unchanged in formula (they read main saldo as today).
```
Invariant: `totalAset[i] = saldoWithoutSavingsAndJoinPlan[i] + SaldoAwalTabungan + JoinPlanAwal` for every mode/month. Status rencana (`TotalAset` Proyeksi vs Rencana) is unaffected because Join Plan is identical in both modes.
Loader: own entries via the normal query filter (includes ended memberships and deleted plans — own history). `RecordedBalanceCalculator.AtAsync`: subtract Σ(setor − tarik) of own Join Plan entries with `cutoff < tanggal <= asOf` (same as savings). Living-cost formula unchanged (D7).

### Access boundary (S1) — the only cross-user read path
`Application/JoinPlans/JoinPlanAccess.cs` is the **only** code that (a) queries `JoinPlans`, `JoinPlanMembers`, `JoinPlanInvites` by plan id or code, and (b) calls `IgnoreQueryFilters()` on `JoinPlanEntries`. Every method that returns other users' data first resolves the caller's active membership. Services (`JoinPlanService`, `JoinPlanInviteService`, exporters) go through it. Pinned by test `JoinPlanBoundaryTests.IgnoreQueryFilters_OnlyInJoinPlanAccess`.

### Concurrency & idempotency
- Every mutation of a plan (entry create/delete, leave, remove member, delete plan, join, invite create/revoke) runs in one DB transaction that first calls `LockJoinPlanAsync(planId)` = `pg_advisory_xact_lock(hashtextextended('joinplan:' || planId, 0))`, then re-reads membership/balances. One plan lock per transaction → no lock-order deadlocks. Balance and the 20-member cap are therefore checked serially.
- Double submit: client-generated `idempotencyKey` per form submission + unique `(user_id, idempotency_key)`; duplicate → 200 with the first entry. Join is naturally idempotent (active-member unique index). FE also disables the submit button while pending.

### Invite code
`JoinCode.Alphabet = "23456789ABCDEFGHJKMNPQRSTUVWXYZ"` (31 chars), `Generate()` = 6 × `RandomNumberGenerator.GetInt32(31)`. `Normalize(string?)` = trim + upper-invariant; `IsWellFormed`. Stored upper-case. Validity per preview section. 31⁶ ≈ 887M combinations + 10/15 min limit.

## File map
### Backend
- [S1] backend/src/Planner.Domain/Entities/JoinPlan.cs, JoinPlanMember.cs, JoinPlanInvite.cs, JoinPlanEntry.cs — create — entities + enums `JoinPlanPeran`, `JoinPlanMemberStatus`; only `JoinPlanEntry : IUserOwned` (follow pattern at: backend/src/Planner.Domain/Entities/SavingsEntry.cs)
- [S1] backend/src/Planner.Domain/JoinPlans/JoinCode.cs — create — alphabet/generate/normalize (pure; generator used by S2)
- [S1] backend/src/Planner.Domain/JoinPlans/JoinPlanMath.cs — create — `Persen`, `Tercapai`, `RunningBalanceStaysNonNegative` (pure)
- [S1] backend/src/Planner.Domain/Common/ErrorCodes.cs — change — 8 codes above (follow pattern at: ErrorCodes.cs:37-40, catalog :53-83)
- [S1] backend/src/Planner.Domain/Calculation/CashflowInput.cs, CashflowResult.cs, CashflowEngine.cs — change — Join Plan inputs/outputs (follow pattern at: CashflowEngine.cs:150-160, :198)
- [S1] backend/src/Planner.Infrastructure/Persistence/Configurations/JoinPlanConfigurations.cs — create — 4 configs (follow pattern at: Configurations/BudgetConfigurations.cs:109)
- [S1] backend/src/Planner.Infrastructure/Persistence/AppDbContext.cs, backend/src/Planner.Application/Abstractions/Abstractions.cs — change — 4 DbSets, filter on `JoinPlanEntry` only, enum conventions, `LockJoinPlanAsync` (follow pattern at: AppDbContext.cs:96)
- [S1] backend/src/Planner.Infrastructure/Persistence/Migrations/<ts>_JoinPlan.cs (+Designer, snapshot) — create (generated)
- [S1] backend/src/Planner.Application/JoinPlans/JoinPlanContracts.cs — create — DTOs + validators (follow pattern at: Application/Savings/SavingsContracts.cs:10-60)
- [S1] backend/src/Planner.Application/JoinPlans/JoinPlanAccess.cs — create — boundary class (see Interfaces)
- [S1] backend/src/Planner.Application/JoinPlans/JoinPlanService.cs — create — list/create/get/update/delete/entries/leave/remove (follow pattern at: Application/Savings/SavingsService.cs:42-100)
- [S1] backend/src/Planner.Application/JoinPlans/DisplayName.cs — create — `EnsureAsync(string? namaTampilan, ct)` shared with S2
- [S1] backend/src/Planner.Application/Calculation/CashflowInputLoader.cs, RecordedBalanceCalculator.cs — change (follow pattern at: CashflowInputLoader.cs:62-72, RecordedBalanceCalculator.cs:23)
- [S1] backend/src/Planner.Application/Summary/SummaryContracts.cs, Summary service, backend/src/Planner.Application/Plans/PlanContracts.cs + PlanService.cs summary rows — change — `MutasiJoinPlan`, `JoinPlan` appended
- [S1] backend/src/Planner.Application/Dashboard/DashboardContracts.cs, DashboardService.cs — change — `SaldoJoinPlan` (follow pattern at: DashboardContracts.cs:28)
- [S1] backend/src/Planner.Api/Endpoints/JoinPlanEndpoints.cs — create — `/api/join-plans*` (follow pattern at: Api/Endpoints/SavingsEndpoints.cs:9)
- [S1] DI registration of `JoinPlanService`, `JoinPlanAccess`, `DisplayName` wherever `SavingsService` is registered
- [S1] backend/tests/Planner.Domain.Tests/JoinPlanEngineTests.cs, JoinCodeTests.cs, JoinPlanMathTests.cs — create (follow pattern at: tests/Planner.Domain.Tests/SavingsEngineTests.cs)
- [S1] backend/tests/Planner.IntegrationTests/JoinPlanTests.cs, JoinPlanAuthorizationTests.cs, JoinPlanConcurrencyTests.cs, JoinPlanBoundaryTests.cs — create; DashboardTests.cs, SummaryTests.cs — change (follow pattern at: tests/Planner.IntegrationTests/SavingsTests.cs). Integration tests need a 2nd/3rd user: reuse the helper `UserScopingTests.cs` uses to register/log in a second client
- [S2] backend/src/Planner.Application/JoinPlans/JoinPlanInviteService.cs, JoinPlanInviteContracts.cs — create — invite CRUD, preview, join
- [S2] backend/src/Planner.Api/Http/JoinCodeRateLimiter.cs — create — singleton with two `PartitionedRateLimiter<string>` fixed windows + `IEndpointFilter`; config `JoinPlan:CodeAttemptLimit` (follow pattern at: Program.cs:73-83, :96-101)
- [S2] backend/src/Planner.Api/Endpoints/GabungEndpoints.cs — create — `/api/gabung/{kode}` GET/POST + filter; backend/src/Planner.Api/Endpoints/JoinPlanEndpoints.cs — change — add `/{id}/invite` GET/POST/DELETE (S1 finished; sequential)
- [S2] backend/src/Planner.Api/Program.cs — change — register `JoinCodeRateLimiter` singleton only
- [S2] backend/src/Planner.Application/Export/AiMarkdownExporter.cs — change — `## Join Plan` (follow pattern at: :266 `AppendTabunganAsync`)
- [S2] backend/src/Planner.Infrastructure/Export/BackupExporter.cs — change — `JoinPlanEntries` (follow pattern at: :35)
- [S2] backend/tests/Planner.IntegrationTests/JoinPlanInviteTests.cs, JoinPlanRateLimitTests.cs — create; ApiFactory.cs — change (`JoinPlan:CodeAttemptLimit=1000` default; rate tests override to 10 via `WithWebHostBuilder`); AiMarkdownTests.cs, ExportTests.cs — change
### Frontend
- [S3] frontend/src/lib/api/join-plans.ts — create — types + hooks below (follow pattern at: src/lib/api/savings.ts:23-42)
- [S3] frontend/src/lib/api/query-keys.ts — change — `joinPlans`, `joinPlan(id)`, `joinPlanInvite(id)`; add `"join-plans"` to `invalidateMoney`
- [S3] frontend/src/app/(app)/join-plan/page.tsx, frontend/src/app/(app)/join-plan/[id]/page.tsx — create (follow pattern at: src/app/(app)/tabungan/page.tsx)
- [S3] frontend/src/components/join-plan/join-plan-list.tsx, join-plan-create-inline.tsx, join-plan-code-field.tsx — create — cards, "+" tile, "Punya kode?" (follow pattern at: components/savings/savings-view.tsx:54-60, savings-entry-inline.tsx:19)
- [S3] frontend/src/components/join-plan/join-plan-detail.tsx, join-plan-entry-inline.tsx, join-plan-members.tsx, join-plan-history.tsx, join-plan-edit-inline.tsx, join-plan-invite.tsx, join-plan-progress.tsx, emoji-color-picker.tsx — create
- [S3] frontend/src/components/shell/nav-items.ts — change — `MORE_NAV` after Tabungan: `{ href: "/join-plan", label: "Join Plan", icon: Users, description: "Nabung bareng untuk satu tujuan" }`
- [S3] frontend/src/mocks/fixtures-join-plans.ts, frontend/src/mocks/handlers/join-plans.ts — create (includes dev mocks for `/api/gabung/:kode` too); handlers/index.ts — change
- [S3] frontend/src/components/join-plan/join-plan.test.tsx — create
- [S4] frontend/src/lib/api/gabung.ts — create — `useGabungPreview`, `useJoinByCode`
- [S4] frontend/src/app/(app)/gabung/[kode]/page.tsx, frontend/src/components/join-plan/gabung-view.tsx — create
- [S4] frontend/src/lib/safe-next.ts — create — move `safeNext` from login-form.tsx:14 unchanged; frontend/src/app/login/login-form.tsx — change — import it; "Daftar" link carries `?next=`; frontend/src/app/daftar/register-form.tsx — change — after success `router.replace(safeNext(next))`; "Masuk" links carry `?next=`
- [S4] frontend/src/lib/api/dashboard.ts, summary.ts, plans.ts — change — new fields (types only)
- [S4] frontend/src/components/dashboard/kpi-cards.tsx — change — "Join Plan" line between "Tabungan" and "Total aset", only when `saldoJoinPlan !== 0` (follow pattern at: kpi-cards.tsx:57)
- [S4] frontend/src/components/summary/summary-table.tsx — change — column "Join Plan" before "Total aset", only when any row `joinPlan !== 0` (follow pattern at: summary-table.tsx:29)
- [S4] frontend/src/components/rencana/plan-grid.tsx — change — footer row "Join Plan" before "Total aset", only when any month non-zero (follow pattern at: plan-grid.tsx:120)
- [S4] frontend/src/mocks/fixtures.ts, fixtures-plans.ts — change — add `saldoJoinPlan: 0`, `joinPlan: 0`, `mutasiJoinPlan: 0`
- [S4] frontend/src/components/join-plan/gabung.test.tsx — create (MSW via `server.use(...)` inline handlers — must not depend on S3 files); app/login/login.test.tsx, app/daftar/register.test.tsx, dashboard/dashboard.test.tsx — change

## Interfaces
Backend (S1 → S2, exporters):
- `public sealed record JoinPlanContext(JoinPlan Plan, JoinPlanMember Me);`
- `JoinPlanAccess`:
  - `Task<JoinPlanContext> RequireMemberAsync(Guid planId, CancellationToken ct)` — 404 per rule; tracked entities.
  - `static void RequireOwner(JoinPlanContext ctx)` — throws `DomainException(JOIN_PLAN_FORBIDDEN, …)`.
  - `Task<IReadOnlyList<JoinPlanEntry>> PlanEntriesAsync(Guid planId, CancellationToken ct)` — IgnoreQueryFilters; caller must hold a `JoinPlanContext` for `planId` (pass it: `PlanEntriesAsync(JoinPlanContext ctx, ct)` preferred).
  - `Task<IReadOnlyDictionary<Guid, long>> BalancesByMemberAsync(JoinPlanContext ctx, CancellationToken ct)`.
  - `Task<IReadOnlyDictionary<Guid, string>> PlanNamesForOwnEntriesAsync(CancellationToken ct)` — plan id → nama, only plans referenced by caller's own entries (exports).
  - `Task<(JoinPlan Plan, JoinPlanInvite Invite)?> FindActiveInviteAsync(string kode, CancellationToken ct)` — null for every invalid case (S2 uses; implemented in S1).
  - `Task<int> ActiveMemberCountAsync(Guid planId, CancellationToken ct)`; `Task<JoinPlanMember?> ActiveMembershipAsync(Guid planId, CancellationToken ct)` (caller's, no throw).
- `Task IAppDbContext.LockJoinPlanAsync(Guid planId, CancellationToken ct)` — must run inside a DB transaction.
- `DisplayName.EnsureAsync(string? namaTampilan, CancellationToken ct)` → throws 400 field `namaTampilan` when the user's name is empty and the input is missing/invalid; sets `User.Name` (caller saves in its tx).
- `public static class JoinCode { const string Alphabet; const int Length = 6; static string Generate(); static string? Normalize(string? raw); static bool IsWellFormed(string code); }`
- `public static class JoinPlanMath { static int Persen(long total, long target); static bool Tercapai(long total, long target); static bool RunningBalanceStaysNonNegative(IEnumerable<(SavingsTipe Tipe, long Nominal)> ordered); }`; `JoinPlanRules { MaxAnggota = 20, MaxNama = 60, InviteDays = 7, MaxKeterangan = 200 }`.
- `CashflowInput` appended: `long JoinPlanAwal = 0, IReadOnlyList<JoinPlanActualAmount>? JoinPlanActuals = null`; `record JoinPlanActualAmount(YearMonth Month, long Setor, long Tarik)`.
- `MonthResult` appended: `long MutasiJoinPlan = 0, long JoinPlan = 0`.
- DTOs (C#, camelCase JSON): `JoinPlanSummaryDto(Guid Id, string Nama, string? Emoji, string? Warna, long Target, DateOnly? TargetTanggal, long Total, int Persen, bool Tercapai, long SaldoSaya, JoinPlanPeran PeranSaya, int JumlahAnggota)`; `JoinPlanListDto(IReadOnlyList<JoinPlanSummaryDto> Aktif, IReadOnlyList<JoinPlanRiwayatDto> Riwayat, int MaksAnggota)`; `JoinPlanRiwayatDto(string Nama, string? Emoji, JoinPlanMemberStatus Status, DateOnly Berakhir, long TotalSetor, long TotalTarik)`; `JoinPlanMemberDto(Guid Id, string Nama, JoinPlanPeran Peran, JoinPlanMemberStatus Status, long Saldo, long TotalSetor, long TotalTarik, DateOnly Bergabung, bool Saya)`; `JoinPlanEntryDto(Guid Id, Guid MemberId, string Nama, SavingsTipe Tipe, long Nominal, DateOnly Tanggal, string? Keterangan, bool Sistem, bool MilikSaya, bool BisaDihapus, DateTimeOffset CreatedAt)`; `JoinPlanDetailDto(…summary fields…, Guid MemberIdSaya, int MaksAnggota, IReadOnlyList<JoinPlanMemberDto> Anggota, IReadOnlyList<JoinPlanEntryDto> Riwayat)`; requests `CreateJoinPlanRequest(string? Nama, long? Target, DateOnly? TargetTanggal, string? Emoji, string? Warna, string? NamaTampilan)`, `UpdateJoinPlanRequest(string? Nama, long? Target, DateOnly? TargetTanggal, string? Emoji, string? Warna)`, `CreateJoinPlanEntryRequest(SavingsTipe? Tipe, long? Nominal, string? Keterangan, Guid? IdempotencyKey)`, `JoinByCodeRequest(string? NamaTampilan)`; `LeaveResultDto(long Dikembalikan)`; S2: `JoinPlanInviteDto(string Kode, string Path, DateTimeOffset Kedaluwarsa, DateTimeOffset Dibuat)`, `JoinPlanInviteEnvelope(JoinPlanInviteDto? Undangan)`, `GabungPreviewDto(string Nama, string? Emoji, string? Warna, string Pengundang, bool SudahBergabung, Guid? JoinPlanId)`, `JoinResultDto(Guid JoinPlanId)`.
- `DashboardTabungan` appended `long SaldoJoinPlan`; `MonthRowDto` + grid summary row appended `long MutasiJoinPlan, long JoinPlan`.

Frontend:
```ts
// S3 lib/api/join-plans.ts
export type JoinPlanPeran = "pemilik" | "anggota";
export type JoinPlanMemberStatus = "aktif" | "keluar" | "dikeluarkan" | "rencana_dihapus";
export type JoinPlanSummary = { id: string; nama: string; emoji: string | null; warna: string | null; target: number;
  targetTanggal: DateStr | null; total: number; persen: number; tercapai: boolean; saldoSaya: number; peranSaya: JoinPlanPeran; jumlahAnggota: number };
export type JoinPlanRiwayat = { nama: string; emoji: string | null; status: Exclude<JoinPlanMemberStatus, "aktif">; berakhir: DateStr; totalSetor: number; totalTarik: number };
export type JoinPlanList = { aktif: JoinPlanSummary[]; riwayat: JoinPlanRiwayat[]; maksAnggota: number };
export type JoinPlanMember = { id: string; nama: string; peran: JoinPlanPeran; status: Exclude<JoinPlanMemberStatus, "rencana_dihapus">;
  saldo: number; totalSetor: number; totalTarik: number; bergabung: DateStr; saya: boolean };
export type JoinPlanEntry = { id: string; memberId: string; nama: string; tipe: "setor" | "tarik"; nominal: number; tanggal: DateStr;
  keterangan: string | null; sistem: boolean; milikSaya: boolean; bisaDihapus: boolean; createdAt: string };
export type JoinPlanDetail = JoinPlanSummary & { memberIdSaya: string; maksAnggota: number; anggota: JoinPlanMember[]; riwayat: JoinPlanEntry[] };
export type JoinPlanInput = { nama: string; target: number; targetTanggal?: DateStr | null; emoji?: string | null; warna?: string | null };
export type JoinPlanInvite = { kode: string; path: string; kedaluwarsa: string; dibuat: string };
useJoinPlans() → GET /api/join-plans                         useJoinPlan(id) → GET /api/join-plans/{id}
useCreateJoinPlan() (JoinPlanInput & { namaTampilan?: string | null }) → POST → JoinPlanDetail   (onSuccess also invalidates queryKeys.me)
useUpdateJoinPlan(id) (JoinPlanInput) → PUT                   useDeleteJoinPlan(id) → DELETE
useCreateJoinPlanEntry(id) ({ tipe, nominal, keterangan?, idempotencyKey }) → POST /entries → JoinPlanEntry
useDeleteJoinPlanEntry(id) (entryId) → DELETE                 useLeaveJoinPlan(id) → POST /keluar → { dikembalikan }
useRemoveJoinPlanMember(id) (memberId) → DELETE /members/{memberId} → { dikembalikan }
useJoinPlanInvite(id, enabled: boolean) → GET /invite → { undangan: JoinPlanInvite | null }
useCreateJoinPlanInvite(id) → POST /invite                    useRevokeJoinPlanInvite(id) → DELETE /invite
// all money mutations onSuccess: invalidateMoney(qc) (now includes "join-plans"); invite mutations invalidate joinPlanInvite(id)

// S4 lib/api/gabung.ts
export type GabungPreview = { nama: string; emoji: string | null; warna: string | null; pengundang: string; sudahBergabung: boolean; joinPlanId: string | null };
useGabungPreview(kode) → GET /api/gabung/{kode} (retry: false)   key ["gabung", kode.toUpperCase()]
useJoinByCode(kode) ({ namaTampilan?: string | null }) → POST /api/gabung/{kode} → { joinPlanId }   onSuccess: invalidate ["join-plans"], queryKeys.me
// S4 type additions: DashboardTabungan += saldoJoinPlan: number; summary MonthRow += mutasiJoinPlan: number; joinPlan: number;
// plans.ts PlanMonthRow += mutasiJoinPlan: number | null; joinPlan: number | null
export function safeNext(next: string | null): string   // lib/safe-next.ts, behaviour unchanged
```
Idempotency (S3): `join-plan-entry-inline.tsx` holds `idempotencyKey = crypto.randomUUID()` in state; same key on retry after error; new key after success or "Batal".

UI copy (final):
- List `/join-plan`: title "Join Plan", subtitle "Nabung bareng untuk satu tujuan"; card "{Rp total} dari {Rp target}", "{persen}%", badge "Tercapai" (tercapai), badge "Pemilik" (owner), "{n} anggota"; empty "Belum ada Join Plan"; tile "Buat Join Plan"; form fields "Nama tujuan", "Target", "Tanggal target (opsional)", "Emoji", "Warna", "Nama tampilan" (only when `me.user.name` blank; help "Nama ini terlihat oleh anggota lain."), buttons "Buat" / "Batal"; code field label "Punya kode undangan?" placeholder "Contoh: K7MPQ2" button "Buka" → `/gabung/{KODE}`; section "Riwayat" badges keluar "Keluar", dikeluarkan "Dikeluarkan", rencana_dihapus "Dihapus".
- Detail: stats "Terkumpul", "Target", "Saldo kamu", progress "{persen}%"; tile "Setor / Tarik" → SegmentedControl "Setor"/"Tarik", "Nominal", "Keterangan (opsional)", "Simpan"/"Batal"; section "Anggota" badges "Pemilik", "Kamu", "Keluar" (keluar & dikeluarkan); owner button "Keluarkan" → inline confirm "Keluarkan {nama}? Saldo {Rp} dikembalikan ke saldo utamanya." buttons "Keluarkan"/"Batal"; after success notice "Buat kode undangan baru agar {nama} tidak bisa bergabung lagi dengan kode lama." + button "Buat kode baru"; section "Riwayat setoran" badge "Sistem", delete confirm "Hapus catatan ini?" "Hapus"/"Batal"; owner "Ubah" (inline edit, same fields as create, "Simpan"); owner "Hapus Join Plan" confirm "Hapus Join Plan ini? Saldo setiap anggota dikembalikan ke saldo utama masing-masing."; member "Keluar dari Join Plan" confirm "Keluar dari Join Plan ini? Saldo kamu {Rp} dikembalikan ke saldo utama."; "Anggota {n}/20".
- Invite panel (owner only): heading "Undang anggota"; code shown large mono; "Berlaku sampai {d MMM yyyy, HH:mm}"; "Salin link" (copies `window.location.origin + path`, toast "Link disalin"); "Bagikan ke WhatsApp" = `<a href="https://wa.me/?text=${encodeURIComponent(`Yuk gabung Join Plan "${nama}": ${url}`)}" target="_blank" rel="noopener noreferrer">`; "Buat kode baru"; "Nonaktifkan"; none → "Belum ada kode undangan aktif." + "Buat kode undangan".
- Gabung `/gabung/[kode]`: "{pengundang} mengajak kamu bergabung ke" + emoji + nama; button "Gabung"; name field as above; `sudahBergabung` → "Kamu sudah bergabung." + "Buka Join Plan"; 404 → "Kode undangan tidak valid atau sudah tidak berlaku." + link "Ke Join Plan"; 429/409 → API `detail`.
- Totals: label "Join Plan" (dashboard BalanceCard, Summary column, Rencana footer).
- Errors: always show API `detail` inline; form keeps its input on error (AC-19).

## Tests
S1 Domain:
- `JoinPlanEngineTests.NoJoinPlan_ResultsIdenticalToBaseline` — seed input (`SeedFixture`) all 3 modes: every `MonthResult` equal to the result without the new params; `JoinPlan` 0, `MutasiJoinPlan` 0, `TotalAset == Saldo + Tabungan`.
- `JoinPlanEngineTests.Deposit_MovesMoneyFromSaldoToJoinPlan` (AC-2) — SaldoAwal 10,000,000, current 2026-12, no flows, JoinPlanActuals Dec setor 1,500,000 → each mode: Saldo 8,500,000, JoinPlan 1,500,000, MutasiJoinPlan 1,500,000, TotalAset 10,000,000, Sisa 0.
- `JoinPlanEngineTests.ReturnTarik_RestoresSaldo` — Nov setor 2,000,000, Dec tarik 2,000,000 → Dec JoinPlan 0, Dec Saldo = baseline.
- `JoinPlanEngineTests.WithSavings_TotalAsetInvariant` — mixed savings + join plan: `TotalAset[i] − baselineSaldo[i] == SaldoAwalTabungan + JoinPlanAwal` every month & mode.
- `JoinCodeTests` — `Alphabet.Length == 31`, contains none of `0 O 1 I L`; 10,000 `Generate()` all length 6 and well-formed; `Normalize(" k7mpq2 ") == "K7MPQ2"`; `IsWellFormed("K7MPQ0") == false`, `("K7MPQ") == false`.
- `JoinPlanMathTests` — `Persen(3_500_000, 5_000_000) == 70`; `Persen(1_500_000, 5_000_000) == 30`; `Persen(4_999_999, 5_000_000) == 99`; `Persen(6_000_000, 5_000_000) == 120`; `Persen(0, x) == 0`; `Tercapai(5_000_000, 5_000_000) == true`; running balance [setor 1000, tarik 1000] without the setor → false.
S1 Integration (`TestClock` today 2026-12-03; users Ani (owner), Budi, Cici):
- `JoinPlanTests.Create_InvalidFields_Returns400` — nama "" / 61 chars, target 0, targetTanggal 2026-12-02, warna "red" → 400 with errors on `nama`, `target`, `targetTanggal`, `warna` (exact messages above).
- `JoinPlanTests.Create_EmptyUserName_RequiresNamaTampilan` — user with Name "" → 400 `errors.namaTampilan`; with "Ani" → 201 and `/api/auth/me` user.name "Ani".
- `JoinPlanTests.Deposit_AC2_DashboardFigures` — saldoAwal 10,000,000, setor 1,500,000 → dashboard `tabungan.saldoUtama` 8,500,000, `saldoJoinPlan` 1,500,000, `totalAset` 10,000,000; summary current row `joinPlan` 1,500,000.
- `JoinPlanTests.Progress_AC3` — target 5,000,000; Ani 1,500,000, Budi 2,000,000 → detail total 3,500,000, persen 70, tercapai false; Budi +2,000,000 more → persen 110, tercapai true.
- `JoinPlanTests.Withdraw_OverBalance_Returns422` — saldo 1,500,000, tarik 2,000,000 → 422 `JOIN_PLAN_INSUFFICIENT`, `saldoTersedia` 1,500,000; Budi's balance is not usable by Ani (Ani tarik 1,600,000 with plan total 3,500,000 → 422).
- `JoinPlanTests.DoubleSubmit_SameKey_OneEntry` (AC-5) — two POSTs same `idempotencyKey` → 201 then 200, same `id`, plan riwayat count 1, dashboard saldoJoinPlan counted once.
- `JoinPlanTests.RemoveMember_AC11` — Budi saldo 2,000,000; Ani DELETE members/{budiMemberId} → 200 `dikembalikan` 2,000,000; Budi's dashboard saldoUtama +2,000,000 and saldoJoinPlan 0; detail total 1,500,000, persen 30; Budi member row `status "dikeluarkan"`, saldo 0, totalSetor 2,000,000; riwayat has system tarik `sistem true`; Budi GET detail → 404; Budi list `riwayat[0].status "dikeluarkan"`.
- `JoinPlanTests.Leave_ReturnsBalance` and `JoinPlanTests.Owner_CannotLeave` — Budi keluar → 200 dikembalikan 2,000,000, status "keluar"; Ani keluar → 409 `JOIN_PLAN_OWNER_CANNOT_LEAVE`; Ani removes herself → 409 same code.
- `JoinPlanTests.DeletePlan_ReturnsAllBalances` (AC-12) — Ani 1,500,000, Budi 2,000,000 → DELETE 204; both receive system tarik of their saldo; both GET detail → 404; both lists show riwayat status "rencana_dihapus"; Budi's Nov entries still in his summary for Nov (past months unchanged).
- `JoinPlanTests.DeleteEntry_Rules` — own manual setor 1,000,000 then tarik 1,000,000: delete setor → 409 `JOIN_PLAN_BALANCE_NEGATIVE`; delete own system entry → 409 `JOIN_PLAN_ENTRY_SYSTEM`; delete own tarik → 204.
- S1 integration tests needing a second member insert the member row directly via the test DbContext (helper `JoinPlanSeed.AddMember(planId, userId)`) because joining by code is S2.
- `JoinPlanAuthorizationTests.NonMember_AllEndpoints_404` (AC-14) — Cici on GET/PUT/DELETE plan, POST entries, DELETE entry, POST keluar, DELETE member, GET/POST/DELETE invite (after S2) → all 404 `NOT_FOUND`.
- `JoinPlanAuthorizationTests.Member_OwnerActions_403` (AC-15) — Budi on PUT, DELETE plan, DELETE members/{x}, invite GET/POST/DELETE (after S2) → 403 `JOIN_PLAN_FORBIDDEN`.
- `JoinPlanAuthorizationTests.Unauthenticated_401` (AC-16) — anonymous client on every endpoint → 401.
- `JoinPlanAuthorizationTests.CannotTouchOtherMembersEntries` (AC-17) — Budi DELETE Ani's entry id → 404 and entry still present; request body with extra `userId`/`memberId` on POST entries is ignored (entry belongs to caller).
- `JoinPlanAuthorizationTests.DeletedPlan_404` — after delete, owner GET/POST entries → 404.
- `JoinPlanTests.Detail_ExposesNoPrivateFields` (AC-13) — Budi's GET detail raw JSON contains neither Ani's email nor Ani's user id nor the string `"userId"`/`"email"`; Ani's entry `keterangan` is null for Budi and "Gaji Desember" for Ani.
- `JoinPlanConcurrencyTests.ConcurrentWithdrawals_NeverNegative` (AC-4) — saldo 1,500,000; 10 parallel tarik 500,000 (distinct keys, separate HttpClients/same user) → exactly 3 × 201, 7 × 422; final saldoSaya 0.
- `JoinPlanConcurrencyTests.ConcurrentDoubleSubmit_OneEntry` — 5 parallel POST same key → exactly one row; all responses share one `id`.
- `JoinPlanBoundaryTests.IgnoreQueryFilters_OnlyInJoinPlanAccess` — scan `backend/src/Planner.Application/**/*.cs` + `Planner.Infrastructure/Export/*.cs`: files containing `JoinPlanEntries` and `IgnoreQueryFilters` = exactly `JoinPlans/JoinPlanAccess.cs`; files referencing `JoinPlanMembers`/`JoinPlanInvites`/`db.JoinPlans` ⊆ {`JoinPlanAccess.cs`, `JoinPlanService.cs`, `JoinPlanInviteService.cs`} (writes only).
- `UserScopingTests` (change) — Cici GET /api/join-plans → `aktif` empty; her dashboard saldoJoinPlan 0 while Ani/Budi have entries.
S2 Integration:
- `JoinPlanInviteTests.Create_ReturnsCodeAndExpiry` (AC-6) — 201, `kode` matches `^[23456789ABCDEFGHJKMNPQRSTUVWXYZ]{6}$`, `path == "/gabung/" + kode`, `kedaluwarsa == now + 7 days`.
- `JoinPlanInviteTests.Regenerate_InvalidatesOld` — old code preview → 404 `JOIN_PLAN_INVITE_INVALID`; new code → 200.
- `JoinPlanInviteTests.Deactivate_JoinFails` — DELETE invite → 204; POST gabung → 404 generic; GET invite → `undangan null`.
- `JoinPlanInviteTests.Preview_ShowsOnlyPublicFields` (AC-8) — body keys exactly {nama, emoji, warna, pengundang, sudahBergabung, joinPlanId}; pengundang "Ani"; lower-case code works.
- `JoinPlanInviteTests.Join_Idempotent` — first 201, second 200 same joinPlanId; active member count +1 only.
- `JoinPlanInviteTests.InvalidCodes_IdenticalError` (AC-9) — malformed "ABC", unknown, expired (clock +7 days +1 s), revoked, plan deleted: status, `code`, `title`, `detail` identical for GET and POST.
- `JoinPlanInviteTests.Join_Full_Returns409` (AC-10) — 20 active members → 21st 409 `JOIN_PLAN_FULL`; after one leaves, join succeeds.
- `JoinPlanInviteTests.ConcurrentJoins_RespectCap` — 19 active, 3 parallel joins by different users → exactly 1 × 201, 2 × 409.
- `JoinPlanInviteTests.Rejoin_AfterRemoval_CreatesNewMembership` — Budi removed, rejoins with a valid code → 201; Ani's detail shows two Budi rows: "dikeluarkan" (with old totals) and "aktif" saldo 0.
- `JoinPlanInviteTests.Join_EmptyName_RequiresNamaTampilan` — 400 `errors.namaTampilan`; with value → 201 and name saved.
- `JoinPlanRateLimitTests.PerUser_11thAttempt_429` (AC-18, limit 10) — 10 previews/joins mixed → non-429; 11th → 429 `JOIN_PLAN_RATE_LIMITED` with `retryAfterSeconds > 0`.
- `JoinPlanRateLimitTests.PerIp_SharedAcrossUsers_429` — users X 5 + Y 5 from same IP → Y's next → 429.
- `JoinPlanRateLimitTests.Unauthenticated_Is401_NotCounted` — anonymous → 401; subsequent 10 authenticated attempts still allowed.
- `ExportTests.Backup_IncludesOwnJoinPlanEntries` — Budi's backup has his entries with `join_plan_nama`; no Ani entries; no `memberId`/`userId` of others.
- `AiMarkdownTests.Markdown_JoinPlanSection` — contains "## Join Plan" and "saldo kamu Rp1.500.000"; user without entries → no "## Join Plan".
S3 (vitest + MSW):
- `join-plan.test.tsx › empty list shows "Belum ada Join Plan" and the + tile`.
- `› create inline form posts and navigates to detail`; `› create with blank me.name shows "Nama tampilan" and sends namaTampilan`; `› 400 shows field errors and keeps inputs`.
- `› detail shows 70% and "Tercapai" only when tercapai`.
- `› setor posts idempotencyKey; retry after 500 reuses the same key; next submit uses a new key`.
- `› tarik 422 shows detail "Saldo kamu di Join Plan ini tidak cukup. Maksimal penarikan Rp1.500.000."`.
- `› other member's entry has no delete button; system entry shows "Sistem" badge and no delete`.
- `› owner sees invite panel, Salin link writes origin + /gabung/K7MPQ2, WhatsApp href starts with https://wa.me/?text=`; `› member sees no invite panel, no Keluarkan, sees "Keluar dari Join Plan"`.
- `› remove member confirm then shows regenerate hint`.
- `› code field uppercases and navigates to /gabung/K7MPQ2`.
- `› MORE_NAV contains Join Plan /join-plan`; existing `no-native-controls.test.ts` stays green.
S4:
- `gabung.test.tsx › preview shows pengundang, nama, emoji and no amounts` (no "Rp" in document).
- `› Gabung posts and routes to /join-plan/{id}`; `› sudahBergabung shows "Kamu sudah bergabung." with link`; `› 404 shows generic text`; `› 429 shows API detail`; `› blank name shows Nama tampilan field`.
- `login.test.tsx › Daftar link keeps next` — with `next=/gabung/K7MPQ2` the link href is `/daftar?next=%2Fgabung%2FK7MPQ2`.
- `register.test.tsx › after register redirects to safe next` (`/gabung/K7MPQ2`) and ignores `//evil.example`.
- `dashboard.test.tsx › shows Join Plan line only when saldoJoinPlan ≠ 0`.

## Review focus
- RF-1 [S1] Concurrent withdrawals / double submits across separate requests must be serialised by the plan advisory lock, never by an in-memory check → test: `JoinPlanConcurrencyTests.ConcurrentWithdrawals_NeverNegative`
- RF-2 [S1] Former members (left/removed) and deleted plans lose access on every endpoint, including entry delete by id → test: `JoinPlanAuthorizationTests.NonMember_AllEndpoints_404`
- RF-3 [S1] Member views leak no email/userId/other members' keterangan → test: `JoinPlanTests.Detail_ExposesNoPrivateFields`
- RF-4 [S1] Records that predate the change: users without Join Plan get identical engine results and dashboard totals → test: `JoinPlanEngineTests.NoJoinPlan_ResultsIdenticalToBaseline`
- RF-5 [S2] Every invalid code cause returns a byte-identical error (no oracle for expired vs revoked vs deleted) → test: `JoinPlanInviteTests.InvalidCodes_IdenticalError`

## Decisions & assumptions
- D1 Data split: `join_plan_entries` is `IUserOwned` (each member's own money feeds their own engine/recorded saldo via the normal query filter). Plan/member/invite tables are not user-owned; every read goes through `JoinPlanAccess` with an explicit membership check; it is the single place allowed to `IgnoreQueryFilters()` (pinned by a boundary test).
- D2 Authorization order: 401 → 400 (body) → 404 (non-member/deleted) → 403 (owner action) → 404 (foreign sub-id). Ended members are non-members (404) and see their history only via `GET /api/join-plans` `riwayat`.
- D3 Entries are always dated today (WIB), no backdating: removes cross-member running-balance-at-date complexity; Tabungan keeps its date field.
- D4 Concurrency: per-plan `pg_advisory_xact_lock` (same mechanism as savings) for every plan mutation; chosen over SERIALIZABLE (no retry loop) and row locks (balances are aggregates, no row to lock).
- D5 Idempotency: client `idempotencyKey` (UUID) per submission, unique per user; duplicate returns the first entry with 200. Retry with a changed payload but same key returns the original entry (only possible when the first request succeeded).
- D6 Rejoin creates a new member row (unique only among active rows); old row keeps its entries and the "Keluar" badge.
- D7 Engine: Join Plan entries are actuals in every mode; no planned rows (PO). Living-cost pacing formula unchanged; it sees Join Plan deposits only through the recorded saldo. Status rencana unaffected (identical in Rencana and Proyeksi).
- D8 Display: Join Plan figure shown in dashboard BalanceCard, Summary column, Rencana footer only when non-zero (keeps today's UI for users without Join Plan). `totalAset` everywhere includes it.
- D9 No QR library exists → share via "Salin link" + WhatsApp `wa.me` link + visible code. No new dependency.
- D10 Rate limiting via endpoint filter (global limiter runs before authentication, so it can't partition by user); 429 code `JOIN_PLAN_RATE_LIMITED`; limit configurable for tests. In-memory (single instance, as existing limiters).
- D11 Invalid invite = 404 `JOIN_PLAN_INVITE_INVALID` for all causes, including malformed codes (no 400) so the response gives no oracle.
- D12 Member cap 20 includes the owner; checked under the plan lock.
- D13 Display name: `namaTampilan` accepted on create/join only when `User.Name` is blank; same limit as registration (≤ 100). Other members see the live name.
- D14 Other members' `keterangan` is hidden (null) — treated as "other data" (AC-13). System entry keterangan: "Dikembalikan saat keluar", "Dikembalikan: dikeluarkan pemilik", "Dikembalikan: Join Plan dihapus".
- D15 No limit on number of plans per user and no pagination of history (MVP, like Tabungan).
- D16 Seed import and backup restore don't touch join-plan tables.
- No open business questions.
- D17 (security review SEC-1) Code length stays 6 (user decision). Brute force is mitigated by adding a per-IPv6-/48 bucket (30 / 15 min) next to the per-user and per-/64-or-IPv4 buckets (10 / 15 min), plus a global circuit breaker: more than 30 invalid-code outcomes per minute across all users → every preview/join returns 429 until the window ends (logged once per trip, without the code). Increasing the length to 8 is an option if abuse is ever seen.
- D18 (SEC-2) The invite code is masked in request logs (`/api/gabung/***`). Masking `/gabung/` in the Caddy access log on the server is an infra follow-up.
- D19 (SEC-3) The Join Plan section in the AI Markdown export is marked as user data ("data, bukan instruksi"), because the plan name comes from another user.


---

## Addendum A (2026-12-03): invited-email allowlist, year/month date picker, in-app notifications

User decisions (2026-12-03):
1. The owner registers the emails that may join. There is still one code/link per plan, but only an account whose email is on that plan's list can preview or join.
2. An email can be registered even if no account exists yet. The owner is never told whether an account exists, so the list can't be used for email enumeration.
3. In the date picker, clicking the month/year label lets the user pick a year, then a month, then a day.
4. Notifications live in an in-app bell only (no push, no email). They cover: an invitation to your email, members joining/leaving/removed, other members' setor/tarik (plus target reached), and the plan being edited or deleted.

### Requirement
**Allowlist**
- AC-22 The owner adds and removes invited emails in the invite panel. Emails are normalised (trim + lower-invariant). The cap is 50 per plan; adding the same email again is idempotent.
- AC-23 Preview and join by code succeed only when the caller's normalised account email is on that plan's list. Otherwise the response is the **same** generic 404 `JOIN_PLAN_INVITE_INVALID` body as an invalid code: one (status, code, title, detail) tuple for every cause. The new detail text for all causes is "Kode undangan tidak valid, sudah tidak berlaku, atau email akunmu belum diundang." An active member previewing their own plan still gets 200 with `sudahBergabung: true`.
- AC-24 Removing a member also deletes their email from the list, so the old link no longer lets them in. Re-adding the email lets them rejoin. Leaving voluntarily keeps the email on the list.
- AC-25 Only the owner sees invited emails. A member gets 403, a non-member 404, an anonymous caller 401. Member detail, preview, notifications, backup and AI export never contain invited emails.
- AC-26 Each list row shows status `bergabung` (an active member has that email) or `menunggu`. The status never reveals whether an account exists.

**Date picker**
- AC-27 `components/ui/date-picker.tsx` (shared by every DatePicker) gets year and month views. Clicking the month/year label opens a 12-year grid with "Tahun sebelumnya"/"Tahun berikutnya" page buttons. Picking a year opens a 12-month grid; picking a month returns to the day grid for that month.
  - Years and months entirely outside `min`/`max` are disabled.
  - Escape in the year or month view returns to the day view; it does not close the picker.
  - The current year and month are marked with `aria-pressed`.
  - Labels: "Pilih tahun", "Pilih bulan".

**Notifications**
- AC-28 A bell in the app header shows the unread count (hidden when 0, "9+" above 9). Clicking it opens an inline dropdown panel (no modal) with the newest 30 notifications and the button "Tandai semua dibaca". Clicking an item marks it read and navigates to its `link`. The empty state reads "Belum ada notifikasi". The count refreshes every 60 s and when the window regains focus.
- AC-29 Events and recipients. The actor never notifies themselves. Every text is built by the server in Bahasa Indonesia.

  | tipe | Trigger | Recipients | judul / pesan (example) | link |
  |---|---|---|---|---|
  | `jp_undangan` | Owner adds an email that belongs to an existing account (201 only); and on registration for each non-deleted plan whose list contains the new email | That account, unless already an active member. At most one `jp_undangan` per (recipient, plan), ever | "Undangan Join Plan" / "Ani mengundang kamu ke 🏝️ Liburan Bali." | always `null`: the code is never included (D24). The item shows "Minta kode undangan ke pemilik." |
  | `jp_gabung` | Join | Active members except the joiner | "Anggota baru" / "Budi bergabung ke 🏝️ Liburan Bali." | `/join-plan/{id}` |
  | `jp_keluar` | Leave | Active members | "Anggota keluar" / "Budi keluar dari 🏝️ Liburan Bali." | `/join-plan/{id}` |
  | `jp_dikeluarkan` | Remove | Removed user, and active members except the owner | removed user: "Kamu dikeluarkan" / "Kamu dikeluarkan dari 🏝️ Liburan Bali. Saldo Rp2.000.000 dikembalikan ke saldo utama."; others: "Budi dikeluarkan dari 🏝️ Liburan Bali." | removed user `/join-plan`; others `/join-plan/{id}` |
  | `jp_setor` / `jp_tarik` | Manual entry create | Active members except the actor | "Setoran baru" / "Budi setor Rp500.000 ke 🏝️ Liburan Bali." (tarik: "Penarikan" / "Budi tarik Rp…") | `/join-plan/{id}` |
  | `jp_tercapai` | Plan total crosses from < target to ≥ target (on setor, or on a target edit) | All active members, including the actor | "Target tercapai 🎉" / "🏝️ Liburan Bali mencapai target Rp5.000.000." | `/join-plan/{id}` |
  | `jp_diubah` | Owner changes nama, target or targetTanggal (not emoji/colour only) | Active members except the owner | "Join Plan diubah" / "Ani mengubah 🏝️ Liburan Bali: target Rp6.000.000." (lists the changed fields) | `/join-plan/{id}` |
  | `jp_dihapus` | Plan deleted | Active members except the owner (snapshot before the delete) | "Join Plan dihapus" / "Ani menghapus 🏝️ Liburan Bali. Saldo Rp1.500.000 dikembalikan ke saldo utama." (per-recipient amount; the amount part is omitted when 0) | `/join-plan` |

  Entry deletion sends no notification. Names are display names (never email), as in member views.
- AC-30 A user reads and updates only their own notifications: another user's id gives 404. Notification text never contains email addresses or user ids. Notifications are written in the same DB transaction as the event, so a rolled-back event produces none.
- AC-31 Retention: at most 200 per user. Inserting beyond that deletes the oldest read ones first, then the oldest overall.

### Slices
- S5 BE allowlist — AC-22..AC-26. Owner `be-2`.
- S7 BE notifications — AC-28 (API), AC-29..AC-31. Owner `be-2`, sent after S5 is done (same service files).
- S6 FE allowlist + gabung copy + DatePicker — AC-22, AC-23 (copy), AC-25, AC-26 (FE), AC-27. Owner `fe-3`.
- S8 FE notification bell — AC-28, AC-29 (render). Owner `fe-3`, sent after S6 is done.
- Order: [S5 ∥ S6] then [S7 ∥ S8]. Each side builds against this contract; the FE uses MSW.

### API contract
#### GET /api/join-plans/{id}/emails (owner)
- 200 `{ "emails": [{ "id": "uuid", "email": "budi@example.com", "status": "menunggu", "ditambahkan": "2026-12-03T10:00:00+07:00" }], "maks": 50 }`, ordered by `ditambahkan`. `status` is `menunggu | bergabung`.
- Errors: 401; 404 for a non-member, former member or deleted plan; 403 for a member who is not the owner.
#### POST /api/join-plans/{id}/emails (owner)
- Body `{ "email": " Budi@Example.com " }`, stored normalised. Validation: required, valid email, ≤ 254 chars; otherwise 400 `VALIDATION_FAILED` with `errors.email: ["Email tidak valid."]`.
- 201 returns the new item. If the email is already listed, 200 returns the existing item.
- 409 `JOIN_PLAN_EMAILS_FULL` "Maksimal 50 email undangan.". Runs under the plan advisory lock.
- The `jp_undangan` notification is created on 201 only.
- 401/403/404 as above.
#### DELETE /api/join-plans/{id}/emails/{emailId} (owner)
- 204. An id that isn't on this plan → 404. 401/403/404 as above.
#### Changes to existing endpoints
- `GET/POST /api/gabung/{kode}`: after the code resolves, if the caller isn't an active member and their normalised `User.Email` isn't on the plan's list → `InvalidCode()`. Same exception and body as an invalid code, and it counts toward the global breaker (D17).
- `DELETE /api/join-plans/{id}/members/{memberId}` deletes the list row that matches the removed user's normalised email, in the same transaction.
- Registration (`POST /api/auth/register`) creates `jp_undangan` notifications for every non-deleted plan whose list contains the new email.
- Generic invalid-code detail text: see AC-23.

#### GET /api/notifications?limit=30
- `limit` 1..50, default 30; otherwise 400.
- 200 `{ "items": [{ "id": "uuid", "tipe": "jp_setor", "judul": "Setoran baru", "pesan": "Budi setor Rp500.000 ke 🏝️ Liburan Bali.", "link": "/join-plan/0193…", "dibaca": false, "dibuat": "2026-12-03T10:00:00+07:00" }], "belumDibaca": 3 }`, newest first.
- `link` may be `null`; for `jp_undangan` it is always `null` (D24). Auth required (401).
- `terlambat`: `[{ "platformId", "platformName", "bulan": "2026-12", "jatuhTempo": "2026-12-10", "sisa": 2650000 }]`, bills still open after the due day of their platform (`tanggalJatuhTempo`). Computed on read, never stored, so an item leaves when its bill is paid; `read-all` does not affect it.
#### GET /api/notifications/unread-count
- 200 `{ "belumDibaca": 3, "terlambat": 1 }`, for polling. `terlambat` is the length of the list above.
#### POST /api/notifications/{id}/read
- 204, idempotent. Another user's or an unknown id → 404.
#### POST /api/notifications/read-all
- 204.

### Data
- `join_plan_invited_emails`:
  - `id` uuid v7, `join_plan_id` FK, `email` varchar(254) normalised, `created_at` timestamptz.
  - Unique (`join_plan_id`, `email`).
  - Not `IUserOwned`. Read and written only through `JoinPlanAccess` and `JoinPlanInviteService`; add it to the boundary test allowlist.
- `notifications` (`IUserOwned`, global filter):
  - `id`, `user_id`, `tipe` (enum, snake_case), `judul` varchar(120), `pesan` varchar(400), `join_plan_id` nullable FK (no cascade; plans are soft-deleted), `created_at`, `read_at` nullable.
  - Index (`user_id`, `read_at`, `created_at desc`).
- Writing notifications for other users must set `UserId` explicitly from membership rows. Do this through one `NotificationWriter` in Application, the only code that sets another user's `UserId`. Its boundary test pins that.
- Migration `JoinPlanEmailsNotifications` covers both tables.

### File map
#### Backend [S5]
- `Domain/Entities/JoinPlanInvitedEmail.cs` (create).
- `Infrastructure/.../Configurations/JoinPlanConfigurations.cs`, `AppDbContext.cs`, `Application/Abstractions/Abstractions.cs` (DbSet).
- Migration (create; it may be generated in S7 to cover both tables, or created in S5 and a second one in S7).
- `Application/JoinPlans/JoinPlanInviteService.cs`, `JoinPlanInviteContracts.cs`, `JoinPlanAccess.cs`, `JoinPlanService.cs`.
- `Domain/Common/ErrorCodes.cs` (`JOIN_PLAN_EMAILS_FULL` 409; new invalid detail).
- `Api/Endpoints/JoinPlanEndpoints.cs` (3 routes).
- Tests: `tests/Planner.IntegrationTests/JoinPlanInvitedEmailTests.cs` (new). Add `JoinPlanSeed.InviteEmail(planId, email)`. Existing tests that join via code must invite the joiner's email first.
#### Backend [S7]
- `Domain/Entities/Notification.cs` (create).
- `Application/Notifications/{NotificationContracts,NotificationService,NotificationWriter}.cs` (create).
- `Api/Endpoints/NotificationEndpoints.cs` (create).
- Hooks in `JoinPlanService.cs`, `JoinPlanInviteService.cs`, and the registration service in `Application/Auth`.
- Config, DbSet, migration.
- Tests: `tests/Planner.IntegrationTests/NotificationTests.cs` (new).
#### Frontend [S6]
- `lib/api/join-plans.ts`: hooks `useJoinPlanEmails`, `useAddJoinPlanEmail`, `useRemoveJoinPlanEmail`; key `["join-plans", id, "emails"]`.
- `components/join-plan/join-plan-invite.tsx`: inline email list, add field, remove buttons, hint "Hanya akun dengan email di daftar ini yang bisa gabung.", badges "Sudah gabung" / "Menunggu".
- `components/join-plan/gabung-view.tsx`: new generic copy.
- `mocks/handlers/join-plans.ts`, `mocks/fixtures-join-plans.ts`.
- `components/ui/date-picker.tsx`, plus tests in `components/ui/date-picker.test.tsx`.
#### Frontend [S8]
- `lib/api/notifications.ts`: hooks; keys `["notifications"]` and `["notifications", "count"]`. Invalidate both from `invalidateMoney` too, so your own actions refresh promptly.
- `components/shell/notification-bell.tsx` (create): bell and dropdown panel, following the popover pattern in `components/ui/status-popover.tsx`.
- `components/shell/top-bar.tsx`: add the bell next to the theme switch (extend `top-bar.test.tsx` if it asserts the header contents).
- `mocks/handlers/notifications.ts`, `mocks/handlers/index.ts`.
- Tests: `components/shell/notification-bell.test.tsx`.

### Tests
- BE `Join_EmailNotInvited_IdenticalToInvalidCode`: preview and join for an uninvited caller give the same tuple as an unknown code.
- BE `Join_InvitedEmail_CaseInsensitive`: listed " Budi@Example.COM "; budi@example.com previews 200 and joins 201.
- BE `Emails_OwnerOnly` (403/404/401 on all 3 routes).
- BE `AddEmail_DuplicateIdempotent_Invalid400_Cap409`.
- BE `RemoveEmail_ThenJoinFails`.
- BE `RemoveMember_DeletesEmail_CannotRejoin_UntilReAdded`.
- BE `Leave_KeepsEmail_CanRejoin`.
- BE `Status_BergabungAfterJoin`.
- BE `NoInvitedEmailInMemberViews`: detail, preview, notifications, backup and AI export contain no invited email string.
- BE `Notifications_FanOut_PerEvent`: one test per AC-29 row asserting recipients, `tipe`, `judul`/`pesan` text and `link`; the actor gets none.
- BE `Tercapai_OnlyOnCrossing`: a second setor after the target was reached sends no second `jp_tercapai`.
- BE `Undangan_OnRegister` and `Undangan_LinkNullWhenNoActiveCode`.
- BE `Notifications_OtherUser404`, `ReadAll`, `UnreadCount`, `Retention200`, `RolledBackEvent_NoNotification`.
- FE invite panel: add shows the normalised email and "Menunggu"; a 400 shows "Email tidak valid." and keeps the input; remove deletes the row; members don't see the list.
- FE gabung: a 404 shows the new generic copy.
- FE DatePicker: header → year grid → 2028 → month grid → Maret → "Maret 2028" day grid → 15 → value `2028-03-15`. With `min` = today, past years/months are disabled. Escape returns to the day view.
- FE bell:
  - The count badge shows, is hidden at 0, and caps at "9+".
  - Opening lists items. Clicking an item posts read and navigates.
  - "Tandai semua dibaca" clears the badge.
  - The empty state shows.
  - A `jp_undangan` item with `link: null` shows "Minta kode undangan baru ke pemilik." and doesn't navigate.

### Review focus
- RF-6 [S5] An uninvited email must be byte-identical to an invalid code (no oracle that the code is valid) → `Join_EmailNotInvited_IdenticalToInvalidCode`.
- RF-7 [S5] A removed member can't rejoin via the old link → `RemoveMember_DeletesEmail_CannotRejoin_UntilReAdded`.
- RF-8 [S7] Cross-user writes only through `NotificationWriter`; a user can't read or mark another user's notification → `Notifications_OtherUser404` plus a boundary test.
- RF-9 [S7] The actor never gets their own event, and `jp_tercapai` fires only on crossing → `Notifications_FanOut_PerEvent`, `Tercapai_OnlyOnCrossing`.

### Decisions
- D20 The allowlist complements the code; the code alone is no longer enough.
- D21 No backfill. Existing plans have empty lists, so nobody new can join until the owner adds emails. This is acceptable because production hasn't been released with Join Plan yet.
- D22 Invited emails are not exported (backup / AI).
- D23 Notifications are pulled by polling (60 s plus on focus), not pushed (no websockets).
- D24 (security review SEC-1, user decision 2026-12-03) An invitation notification never contains the invite code or a `/gabung` link. Registration has no email verification, so an unverified email must not be enough on its own: joining always needs both the code from the owner (shared out of band, e.g. WhatsApp) and an invited email.
- D25 (SEC-2) Anti-flood: at most one `jp_undangan` per (recipient, plan), and POST `/emails` is limited to 30 per hour per user (429).
- D26 Accepted risks (security review):
  - SEC-3: a member can flood the others with setor/tarik notifications; the owner can remove that member.
  - SEC-4: timing on email add can hint whether an account exists; `/daftar` already returns 409 for taken emails.
  - SEC-5: the `bergabung` status lets the owner confirm a member's email; this is intended (AC-26).
  - Email verification would remove the unverified-email risk entirely. It is a follow-up and needs email infrastructure.
