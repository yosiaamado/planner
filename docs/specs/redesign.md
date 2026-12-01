# Redesign UI — "bento dark" + light mode

## Repo context
- Frontend only: `frontend/` (Next.js 16 App Router, Tailwind 4 via `@theme inline` in `src/app/globals.css`, TanStack Query, Recharts, MSW mocks, Vitest). Read `frontend/AGENTS.md` first (Next 16 differs from training data).
- Commands (from `frontend/`): `npm run lint`, `npx tsc --noEmit`, `npm run build`, `npm test` (132/132 green before this work).
- Visual check: `NEXT_PUBLIC_API_MOCKS=1 npm run dev` (http://localhost:3000, MSW mocks; any email + password ≥ 1 char logs in per mocks). The docker stack on https://localhost:8443 uses a self-signed cert that the in-app browser rejects — use the dev server.
- Existing semantic tokens in `globals.css` (`--background --surface --surface-2 --border --text --text-muted --accent* --danger* --warning* --success* --ring --overlay`) already drive every component. Restyle **through tokens first**, then layout.
- CSP (`next.config.ts`): `script-src 'self' 'unsafe-inline'`, `style-src 'self' 'unsafe-inline'`, `connect-src 'self'`, no external fonts/CDNs → fonts must be self-hosted (`next/font/local` or `@fontsource*`).
- No backend/API change. Don't touch `backend/`, `src/lib/api/*` contracts, or mocks' data shapes (you may add mock fields only if a visual needs data the API already returns).

## Requirement
User: "buat designnya seperti ini, tapi sediain juga light mode". References (local only, gitignored): `docs/design/refs/1.png` (primary: "Insighta" — black canvas, large rounded bento cards, violet accent, lime/green positive pills, orange-red negative pills, pill tab nav top-center, glowing area/line chart with pill tooltip, heatmap, segmented radial gauge, donut, violet gradient "insight" card), `2.png`–`5.png` (same language: bar charts with one highlighted bar, calendar card, invoices list, payment history table, heatmap, green-accent variant, orange/violet leads). Take the **design language**, not the content, logo or brand names.

### Design language to implement
- Canvas near-black (`~#0a0a0b`), cards one step lighter (`~#141416`) with a hairline border (`white/6%`) and radius ~20–24px; generous inner padding; 12–16px gaps; bento grid that spans columns/rows.
- Primary accent violet (`~#8b5cf6` / `#a78bfa` family) for primary actions, active nav pill, chart series, highlights. Positive = lime/green pill, negative = orange-red pill, warning = amber. Keep red for MINUS (PRD: negatives red with minus sign + text label).
- Big numeric display type for KPIs (light/regular weight, tight tracking, tabular nums), small muted labels, delta pill next to the number, small round "↗" icon button in the card corner.
- Nav: desktop = top bar with brand left, **pill segmented tabs** center (Dashboard, Rencana, Catat, Summary, + "Lainnya" menu), icon buttons right (theme toggle, Catat, avatar/logout). Mobile keeps bottom nav + FAB, restyled as a floating pill bar.
- Charts: smooth area/line with violet glow + soft gradient fill, faint grid, active point with a vertical capsule highlight and pill tooltip; bars with one highlighted (selected/current) bar; heatmap of rounded squares in violet intensities with a hatched pattern for "no data"; segmented radial gauge; donut with gap between segments.
- Insight card: violet gradient card with subtle sparkle/noise, large sentence with a highlighted number chip.
- **Light mode**: same layout and accent; canvas `~#f4f4f6`, cards white with soft shadow + hairline border, text near-black; chart glow reduced; contrast ≥ 4.5:1 for text in both themes.
- Motion: subtle (card fade-up on load, count-up on KPI numbers, chart draw-in), all disabled under `prefers-reduced-motion`.

### Theme
- Three modes: **Sistem (default) / Terang / Gelap**, toggle in the top bar (and in Pengaturan). Persist in `localStorage` key `dp-theme`; apply via `data-theme` on `<html>` set by a tiny inline script in `<head>` before paint (no flash). `prefers-color-scheme` still used when mode = Sistem. Update `metadata.themeColor` / `<meta name="theme-color">` to the new canvases.

### Acceptance criteria
- AC-1 Tokens: `globals.css` defines the new palette for light and dark (`[data-theme=light]`, `[data-theme=dark]`, and system fallback); every page renders correctly in both; no hard-coded hex in components except chart/gradient definitions that read CSS vars.
- AC-2 Theme toggle: Sistem/Terang/Gelap, persisted, no flash on reload, applies instantly.
- AC-3 Shell: desktop top pill nav + right icon actions; mobile floating bottom pill nav + FAB; current page = filled pill; ≥44px targets; keyboard focus visible.
- AC-4 Dashboard bento (maps the reference to our data, all from existing `/api/dashboard` + `/api/bills`):
  - KPI cards: Saldo sekarang, Masuk bulan ini (realisasi vs rencana), Keluar bulan ini — big number + delta/status pill.
  - Large card: Proyeksi saldo 12 bulan — glowing area chart, 0-line and buffer line, active-month capsule + pill tooltip; MINUS months marked red.
  - Insight card (violet gradient): the minus warning ("Januari 2027 diproyeksikan minus Rp…") or, when none, tabungan aman; number in a chip.
  - Gauge card: progress tagihan bulan ini (lunas/total) as segmented radial gauge with % in the middle.
  - Donut card: komposisi keluar bulan ini per jenis (or per platform top-5 + "Lainnya") from data already available; if the dashboard response lacks it, use bills list (`rencana` per platform) — no API change.
  - Bills card: belum lunas list (existing behaviour incl. tap → catat, tandai lunas, undo) restyled as a list like the reference "Invoices"/"Payment history".
  - "Kapan bebas utang" card with a thin progress bar.
  - Existing dashboard tests keep passing (texts like "Januari 2027 diproyeksikan minus …" stay).
- AC-5 Other pages restyled to the same system (cards, tables, pills, sheets, forms, empty/loading/error states): Rencana grid, Catat list + filters + form sheet, Summary (table + charts: stacked bars per jenis with highlighted month, saldo line), Pinjaman list/detail/form, Simulasi (scenario cards side by side, result chart), Platform, Riwayat (trend bars + heatmap-style months is welcome), Pengaturan (incl. theme setting, devices), Export, Login (centered card on the dark canvas with a soft violet glow), Lainnya, Offline.
- AC-6 No functional regression: all existing tests pass (update only selectors/assertions that depended on removed markup, never behaviour); lint/tsc/build clean.
- AC-7 Accessibility: contrast ≥ 4.5:1 body text / 3:1 large text & UI in both themes; status never by color alone (keep text labels like "MINUS", "Lunas"); reduced motion respected.

## Slices
- **R1** design system + theme + shell + Dashboard — AC-1, AC-2, AC-3, AC-4 (+AC-6/7 for its files) — engineer `fe-design` (one call; runs first).
- **R2a** Rencana, Catat, Pinjaman, Platform, Pengaturan, Login, Lainnya, Offline — AC-5/6/7 — engineer `fe-pages-a` (after R1, parallel with R2b).
- **R2b** Summary, Simulasi, Riwayat, Export — AC-5/6/7 — engineer `fe-pages-b` (after R1, parallel with R2a).

## File map (owners)
- [R1] `src/app/globals.css`, `src/app/layout.tsx` (fonts, theme script, themeColor), `src/components/ui/*` (restyle + new primitives: `card.tsx` (Card, CardHeader, CardAction), `stat.tsx` (big number + delta pill), `pill-tabs.tsx`, `icon-button.tsx`, `theme-toggle.tsx`, `chart-kit/*` (shared Recharts helpers: gradient defs, glow line, pill tooltip, capsule cursor, gauge, donut, heatmap cell)), `src/lib/theme.ts`, `src/components/shell/*`, `src/components/pwa/*` (only if theme color matters), `src/components/dashboard/*`, `src/app/(app)/page.tsx`, `src/app/(app)/layout.tsx`.
- [R2a] `src/components/{rencana,transactions,loans,platform,settings}/*`, `src/app/(app)/{rencana,catat,pinjaman,platform,pengaturan,lainnya}/**` except `pengaturan/export`, `src/app/login/*`, `src/app/offline/*`.
- [R2b] `src/components/{summary,simulation,history,export}/*`, `src/app/(app)/{summary,simulasi,riwayat}/**`, `src/app/(app)/pengaturan/export/**`.
- R2 engineers **use** R1's primitives and `chart-kit`; they do not edit R1 files. Missing primitive → build it locally in their own folder and mention it in the report.

## Interfaces (R1 → R2)
R1 must list in its report the final exported API of: `Card`, `Stat`, `PillTabs`, `IconButton`, `ThemeToggle`, `Badge` variants, `Button` variants, `Sheet`, chart-kit exports, and the token names (Tailwind classes) for canvas/card/border/text/muted/accent/positive/negative/warning + chart series colors. R2 builds only on those.

## Tests
- [R1] `theme.test.ts` — stored "dark" → `data-theme="dark"`; "system" removes attribute and follows media; toggle cycles and persists `dp-theme`.
- [R1] `theme-toggle.test.tsx` — renders 3 options with accessible names "Sistem", "Terang", "Gelap"; selecting updates `<html data-theme>`.
- [R1] `dashboard.test.tsx` (existing, extended) — gauge shows "x dari y lunas" text equivalent; insight card shows the minus sentence; donut has an accessible summary list.
- [R1] `pill-tabs.test.tsx` — current route has `aria-current="page"`.
- [R2a/R2b] existing tests stay green; add a test only where markup logic changes (e.g. new tabs/segmented controls).

## Review focus
- RF-1 [R1] Theme flash/hydration: inline script and `suppressHydrationWarning` on `<html>`; no React hydration warning; CSP still satisfied → test `theme.test.ts` + manual reload check in both modes.
- RF-2 [R1] Charts read colors from CSS vars so they switch with theme without reload → verified visually in both themes; chart-kit uses `var(--…)` not literal hex.
- RF-3 [R1/R2] Contrast of muted text and pills on the near-black and white canvases (lime pill text, violet on dark) → measured, reported per theme.
- RF-4 [R2a] Rencana grid stays usable: sticky column, horizontal scroll, loan-locked cells still visibly locked in both themes → existing `rencana-grid.test.tsx` + visual.
- RF-5 [R1] Status never color-only (MINUS, Di bawah buffer, Lunas, Sebagian) → existing tests asserting text labels stay green.

## Decisions & assumptions
- Dark is the hero look; light is a full first-class theme. Default = follow system.
- Brand name stays "Debt Planner" (no "Insighta" or other reference names/logos).
- No API changes; dashboard visuals use existing data only.
- Skills: every FE engineer loads `fe-base`, `fe-dashboard`, `fe-native-feel`, `frontend-patterns` (and reads `fe-scroll`, which by its own rule targets landing pages — apply only if a piece fits, e.g. the login hero; say so in the report).

## R1 delivered — interfaces for R2 (binding)
All under `@/components/ui/…`. Mock login: `pengguna@example.com` / `password123`.
- `Card` (`card`): `<Card tone="default|flat|insight" as="section|div|article" index={n}>` (index → staggered fade-up), radius 24px. `<CardHeader title titleId? eyebrow? action? />` (h2). `<CardAction href? label onClick? />` round ↗.
- `Stat` (`stat`): `<Stat label amount? format? value? delta?={{label,tone,trend?}} caption? negative? size?="lg|md" />`. `AnimatedNumber` / `CurrencyText` (`animated-number`).
- `PillTabs` (`pill-tabs`): `items:{href,label,icon?,active?}[]`, `label`, `variant?:"top"|"dock"`.
- `SegmentedControl` (`segmented-control`): `<SegmentedControl options={{value,label,icon?,iconOnly?}[]} value onChange label />` — use for mode/period/filter toggles.
- `ThemeToggle` (`theme-toggle`) + `useTheme()` → `{mode,setMode}`. **R2a must add `<ThemeToggle/>` to Pengaturan.**
- `IconButton` / `IconLink` / `iconButtonClass()` (`icon-button`): `label` required, `variant:"outline"|"ghost"|"accent"`, `size:"sm"|"md"`.
- `Button` variants `primary|secondary|ghost|danger`; `Badge` tone `neutral|accent|success|warning|danger` + `trend?`; `MonthStatusBadge`, `BillStatusBadge`; `Sheet`, `Skeleton`, field `inputClass` (same APIs, restyled).
- chart-kit (`ui/chart-kit`): `AreaGradient({id,color?})`, `CapsuleCursor`, `PillTooltip<T>({render})`, `Gauge({value,max,segments?,children})`, `Donut({data:{key,value,color?}[],size?,thickness?,gap?,children})`, `HeatCell({level:0..4|null,title?})`, `SERIES`, `SERIES_OTHER`, `AXIS_TICK`, `GRID_STROKE`, `CHART_GLOW_CLASS`, `useReducedMotion`.
- Tokens: `bg-background`, `bg-surface`, `bg-surface-2`, `bg-surface-3`, `.glass`, `border-border`, `border-border-strong`, `text-text`, `text-muted`, `bg-accent text-accent-fg`, `bg-accent-soft text-accent-text`, `text-success|warning|danger` + `bg-*-soft`, `bg-chart-1..5`, `var(--chart-other)`, `bg-tooltip text-tooltip-fg`, `shadow-card`, `.hatch`, `.insight-surface`. Radii 12px controls / `rounded-3xl` cards / full pills. Font Geist, light figures, tabular-nums.
- Test env: `vitest.setup.ts` reports reduced-motion true; `testTimeout` 15s.
