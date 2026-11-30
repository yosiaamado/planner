import { http, HttpResponse } from "msw";
import type { HistoryMonth } from "@/lib/api/history";
import { addMonths } from "@/lib/month";

const NAMES = ["Paylater B", "Paylater A", "Paylater C", "Pinjol D", "Paylater F"];

function build(): HistoryMonth[] {
  return Array.from({ length: 27 }, (_, i) => {
    const bulan = addMonths("2024-09", i);
    const items =
      i === 0
        ? [
            { platformId: "p-paylater-b", platformName: "Paylater B", nominal: 1870000 },
            { platformId: "p-paylater-a", platformName: "Paylater A", nominal: 1960000 },
            { platformId: "p-paylater-c", platformName: "Paylater C", nominal: 2000000 },
          ]
        : NAMES.slice(0, 3 + (i % 3)).map((name, k) => ({
            platformId: `p-${k}`,
            platformName: name,
            nominal: 1500000 + ((i * 137_000 + k * 410_000) % 2_300_000),
          }));
    return {
      bulan,
      status: "lunas",
      pendapatanBersih: i % 5 === 4 ? null : 6500000 + i * 120000,
      pendapatanRumus: i % 5 === 4 ? "=SUM(B4:B6)" : null,
      needs: i % 3 === 0 ? null : 2500000,
      totalCicilan: items.reduce((s, it) => s + it.nominal, 0),
      items,
    };
  });
}

export const historyHandlers = [http.get("*/api/history", () => HttpResponse.json({ months: build() }))];
