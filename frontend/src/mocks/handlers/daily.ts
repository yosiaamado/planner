import { http, HttpResponse, type RequestHandler } from "msw";
import type {
  DailyBudgets, DailyCategory, DailyCategoryInput, DailyCategorySpend, DailyEntry, DailyEntryInput, DailyKind, DailyOverview,
} from "@/lib/api/daily";
import { budgetMonthOf, budgetPeriod } from "@/lib/budget-month";
import { addDays, todayJakarta } from "@/lib/month";
import { DAILY_BUDGET, dailyLinks, makeDailyCategories, makeDailyEntries } from "../fixtures-daily";
import { problem } from "./problem";
import { state } from "./state";

function fresh() {
  const categories = makeDailyCategories();
  return { categories, entries: makeDailyEntries(categories), budgets: [] as { categoryId: string; bulan: string; nominal: number }[], seq: 100 };
}

export const dailyMock = fresh();

export function resetDailyMock() {
  Object.assign(dailyMock, fresh());
}

function withCount(c: DailyCategory): DailyCategory {
  return { ...c, entryCount: dailyMock.entries.filter((e) => e.categoryId === c.id).length };
}

function toEntry(body: DailyEntryInput, category: DailyCategory, id: string, createdAt: string): DailyEntry {
  const now = new Date().toISOString();
  return {
    id, kind: category.kind, tanggal: body.tanggal, bulan: budgetMonthOf(body.tanggal, state.settings.tanggalBatasGaji), nominal: body.nominal, catatan: body.catatan || null,
    categoryId: category.id, categoryName: category.name, categoryIcon: category.icon, categoryWarna: category.warna,
    platformId: category.kind === "expense" ? dailyLinks.expense!.platformId : dailyLinks.income!.platformId,
    createdAt, updatedAt: now,
  };
}

function validate(body: DailyEntryInput): Response | DailyCategory {
  if (!Number.isInteger(body.nominal) || body.nominal < 1) {
    return problem(400, "VALIDATION_FAILED", "Periksa kembali isian Anda.", { errors: { nominal: ["Nominal harus lebih dari 0."] } });
  }
  const category = dailyMock.categories.find((c) => c.id === body.categoryId);
  if (!category) return problem(404, "NOT_FOUND", "Kategori tidak ditemukan.");
  if (category.isArchived) return problem(422, "DAILY_CATEGORY_ARCHIVED", "Kategori ini sudah diarsipkan. Pilih kategori lain.");
  return category;
}

function overview(bulan: string): DailyOverview {
  const today = todayJakarta();
  const batas = state.settings.tanggalBatasGaji;
  const current = budgetMonthOf(today, batas);
  const { mulai, selesai } = budgetPeriod(bulan, batas);
  const dates: string[] = [];
  for (let d = mulai; d <= selesai; d = addDays(d, 1)) dates.push(d);
  const days = dates.length;
  const inMonth = dailyMock.entries.filter((e) => e.bulan === bulan);
  const expenses = inMonth.filter((e) => e.kind === "expense");
  const spent = expenses.reduce((s, e) => s + e.nominal, 0);
  const spentToday = bulan === current ? expenses.filter((e) => e.tanggal === today).reduce((s, e) => s + e.nominal, 0) : 0;
  const remainingDays = bulan === current ? dates.filter((d) => d >= today).length : bulan > current ? days : 0;
  const sisaBulanIni = DAILY_BUDGET - spent;
  const isCurrent = bulan === current;
  const jatahHariIni = isCurrent ? Math.floor(Math.max(0, DAILY_BUDGET - (spent - spentToday)) / remainingDays) : null;
  const budgetRows = dailyMock.budgets.filter((b) => b.bulan === bulan);

  const perCategory: DailyCategorySpend[] = dailyMock.categories
    .filter((c) => c.kind === "expense")
    .map((c) => {
      const catSpent = expenses.filter((e) => e.categoryId === c.id).reduce((s, e) => s + e.nominal, 0);
      const row = budgetRows.find((b) => b.categoryId === c.id);
      return { c, catSpent, row };
    })
    .filter(({ catSpent, row }) => catSpent > 0 || row)
    .map(({ c, catSpent, row }) => ({
      categoryId: c.id, name: c.name, icon: c.icon, warna: c.warna, spent: catSpent,
      budget: row?.nominal ?? null, sisa: row ? row.nominal - catSpent : null,
      status: !row ? "tanpa_budget" : catSpent > row.nominal ? "over" : catSpent * 5 >= row.nominal * 4 ? "hampir" : "aman",
    }));

  return {
    bulan, today, daysInMonth: days, remainingDays, links: dailyLinks, budget: DAILY_BUDGET, spent, spentToday, sisaBulanIni,
    sisaPerHari: remainingDays === 0 ? null : sisaBulanIni <= 0 ? 0 : Math.floor(sisaBulanIni / remainingDays),
    jatahHariIni,
    sisaHariIni: jatahHariIni === null ? null : jatahHariIni - spentToday,
    overBudget: spent > DAILY_BUDGET,
    income: { rencana: 0, realisasi: inMonth.filter((e) => e.kind === "income").reduce((s, e) => s + e.nominal, 0) },
    perDay: dates.map((tanggal) => {
      const of = inMonth.filter((e) => e.tanggal === tanggal);
      return {
        tanggal,
        expense: of.filter((e) => e.kind === "expense").reduce((s, e) => s + e.nominal, 0),
        income: of.filter((e) => e.kind === "income").reduce((s, e) => s + e.nominal, 0),
      };
    }),
    perCategory,
    categoryBudgetTotal: budgetRows.reduce((s, b) => s + b.nominal, 0),
  };
}

function badMonth(bulan: string | null) {
  return !bulan || !/^\d{4}-(0[1-9]|1[0-2])$/.test(bulan);
}

export const dailyHandlers: RequestHandler[] = [
  http.get("*/api/daily/overview", ({ request }) => {
    const bulan = new URL(request.url).searchParams.get("bulan") ?? budgetMonthOf(todayJakarta(), state.settings.tanggalBatasGaji);
    if (badMonth(bulan)) return problem(400, "VALIDATION_FAILED", "Bulan tidak valid.", { errors: { bulan: ["Bulan tidak valid."] } });
    return HttpResponse.json(overview(bulan));
  }),

  http.get("*/api/daily/entries", ({ request }) => {
    const q = new URL(request.url).searchParams;
    const bulan = q.get("bulan");
    if (badMonth(bulan)) return problem(400, "VALIDATION_FAILED", "Bulan tidak valid.", { errors: { bulan: ["Bulan tidak valid."] } });
    const list = dailyMock.entries.filter((e) => e.bulan === bulan && (!q.get("kind") || e.kind === q.get("kind")) && (!q.get("categoryId") || e.categoryId === q.get("categoryId")));
    const dates = [...new Set(list.map((e) => e.tanggal))].sort().reverse();
    const days = dates.map((tanggal) => {
      const entries = list.filter((e) => e.tanggal === tanggal).sort((a, b) => b.createdAt.localeCompare(a.createdAt));
      return {
        tanggal,
        expense: entries.filter((e) => e.kind === "expense").reduce((s, e) => s + e.nominal, 0),
        income: entries.filter((e) => e.kind === "income").reduce((s, e) => s + e.nominal, 0),
        entries,
      };
    });
    return HttpResponse.json({ bulan, days, truncated: false });
  }),
  http.post("*/api/daily/entries", async ({ request }) => {
    const body = (await request.json()) as DailyEntryInput;
    const category = validate(body);
    if (category instanceof Response) return category;
    const entry = toEntry(body, category, `d-${++dailyMock.seq}`, new Date().toISOString());
    dailyMock.entries.push(entry);
    return HttpResponse.json(entry, { status: 201 });
  }),
  http.put("*/api/daily/entries/:id", async ({ request, params }) => {
    const idx = dailyMock.entries.findIndex((e) => e.id === params.id);
    if (idx < 0) return problem(404, "NOT_FOUND", "Catatan tidak ditemukan.");
    const body = (await request.json()) as DailyEntryInput;
    const category = validate(body);
    if (category instanceof Response) return category;
    dailyMock.entries[idx] = toEntry(body, category, dailyMock.entries[idx].id, dailyMock.entries[idx].createdAt);
    return HttpResponse.json(dailyMock.entries[idx]);
  }),
  http.delete("*/api/daily/entries/:id", ({ params }) => {
    const idx = dailyMock.entries.findIndex((e) => e.id === params.id);
    if (idx < 0) return problem(404, "NOT_FOUND", "Catatan tidak ditemukan.");
    dailyMock.entries.splice(idx, 1);
    return new HttpResponse(null, { status: 204 });
  }),

  http.get("*/api/daily/categories", ({ request }) => {
    const q = new URL(request.url).searchParams;
    const kind = q.get("kind");
    const archived = q.get("includeArchived") === "true";
    const kindRank = (k: DailyKind) => (k === "expense" ? 0 : 1);
    const list = dailyMock.categories
      .filter((c) => (!kind || c.kind === kind) && (archived || !c.isArchived))
      .sort((a, b) => kindRank(a.kind) - kindRank(b.kind) || a.sortOrder - b.sortOrder);
    return HttpResponse.json(list.map(withCount));
  }),
  http.post("*/api/daily/categories", async ({ request }) => {
    const body = (await request.json()) as DailyCategoryInput & { kind: DailyKind };
    const name = body.name.trim();
    if (dailyMock.categories.some((c) => c.kind === body.kind && c.name.toLowerCase() === name.toLowerCase())) {
      return problem(409, "DAILY_CATEGORY_NAME_TAKEN", "Nama kategori sudah dipakai.");
    }
    const sortOrder = Math.max(0, ...dailyMock.categories.filter((c) => c.kind === body.kind).map((c) => c.sortOrder)) + 1;
    const created: DailyCategory = { id: `c-${++dailyMock.seq}`, kind: body.kind, name, icon: body.icon, warna: body.warna, sortOrder, isArchived: false, entryCount: 0 };
    dailyMock.categories.push(created);
    return HttpResponse.json(created, { status: 201 });
  }),
  http.put("*/api/daily/categories/order", async ({ request }) => {
    const body = (await request.json()) as { kind: DailyKind; ids: string[] };
    body.ids.forEach((id, i) => {
      const c = dailyMock.categories.find((x) => x.id === id && x.kind === body.kind);
      if (c) c.sortOrder = i + 1;
    });
    return new HttpResponse(null, { status: 204 });
  }),
  http.put("*/api/daily/categories/:id", async ({ request, params }) => {
    const c = dailyMock.categories.find((x) => x.id === params.id);
    if (!c) return problem(404, "NOT_FOUND", "Kategori tidak ditemukan.");
    const body = (await request.json()) as DailyCategoryInput;
    const name = body.name.trim();
    if (dailyMock.categories.some((x) => x.id !== c.id && x.kind === c.kind && x.name.toLowerCase() === name.toLowerCase())) {
      return problem(409, "DAILY_CATEGORY_NAME_TAKEN", "Nama kategori sudah dipakai.");
    }
    Object.assign(c, { name, icon: body.icon, warna: body.warna });
    return HttpResponse.json(withCount(c));
  }),
  http.post("*/api/daily/categories/:id/:action", ({ params }) => {
    const c = dailyMock.categories.find((x) => x.id === params.id);
    if (!c) return problem(404, "NOT_FOUND", "Kategori tidak ditemukan.");
    c.isArchived = params.action === "archive";
    return HttpResponse.json(withCount(c));
  }),

  http.get("*/api/daily/budgets", ({ request }) => {
    const bulan = new URL(request.url).searchParams.get("bulan");
    if (badMonth(bulan)) return problem(400, "VALIDATION_FAILED", "Bulan tidak valid.");
    const items = dailyMock.budgets.filter((b) => b.bulan === bulan).map(({ categoryId, nominal }) => ({ categoryId, nominal }));
    return HttpResponse.json({ bulan: bulan as string, items } satisfies DailyBudgets);
  }),
  http.put("*/api/daily/budgets", async ({ request }) => {
    const body = (await request.json()) as DailyBudgets;
    for (const item of body.items) {
      dailyMock.budgets = dailyMock.budgets.filter((b) => !(b.bulan === body.bulan && b.categoryId === item.categoryId));
      if (item.nominal > 0) dailyMock.budgets.push({ ...item, bulan: body.bulan });
    }
    const items = dailyMock.budgets.filter((b) => b.bulan === body.bulan).map(({ categoryId, nominal }) => ({ categoryId, nominal }));
    return HttpResponse.json({ bulan: body.bulan, items } satisfies DailyBudgets);
  }),
  http.post("*/api/daily/budgets/copy", async ({ request }) => {
    const body = (await request.json()) as { sourceMonth: string; targetMonth: string; overwrite: boolean };
    let copied = 0;
    let skipped = 0;
    for (const row of dailyMock.budgets.filter((b) => b.bulan === body.sourceMonth)) {
      const exists = dailyMock.budgets.some((b) => b.bulan === body.targetMonth && b.categoryId === row.categoryId);
      if (exists && !body.overwrite) {
        skipped++;
        continue;
      }
      dailyMock.budgets = dailyMock.budgets.filter((b) => !(b.bulan === body.targetMonth && b.categoryId === row.categoryId));
      dailyMock.budgets.push({ ...row, bulan: body.targetMonth });
      copied++;
    }
    return HttpResponse.json({ copied, skipped });
  }),
];
