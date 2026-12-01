"use client";

import { CategoryBudgetList } from "./category-budget-list";
import { CategoryManager } from "./category-manager";
import { MonthNav, useBulanParam } from "./month-nav";

export function KategoriView() {
  const { bulan, current, setBulan } = useBulanParam();
  return (
    <div className="space-y-4">
      <h1 className="sr-only">Kategori Daily Budget</h1>
      <MonthNav bulan={bulan} current={current} onChange={setBulan} />
      <div className="grid gap-4 lg:grid-cols-2 lg:items-start">
        <CategoryBudgetList bulan={bulan} />
        <CategoryManager />
      </div>
    </div>
  );
}
