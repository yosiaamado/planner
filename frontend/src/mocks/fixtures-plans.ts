import type { Transaction } from "@/lib/api/transactions";
import { addMonths } from "@/lib/month";

export type MockCell = { platformId: string; bulan: string; manual: number; loan: number; loanIds: string[] };

export function makePlanCells(): MockCell[] {
  const cells: MockCell[] = [];
  const manual = (platformId: string, bulan: string, nominal: number) => cells.push({ platformId, bulan, manual: nominal, loan: 0, loanIds: [] });
  for (let i = 0; i < 13; i++) {
    const m = addMonths("2026-12", i);
    if (i > 0) manual("p-gaji", m, 9000000);
    manual("p-kos", m, 2000000);
    manual("p-hidup", m, i === 0 ? 3000000 : 3000000);
    if (i < 4) manual("p-paylater-a", m, 2650000);
    if (i > 0) cells.push({ platformId: "p-loan1", bulan: m, manual: 0, loan: 1500000, loanIds: ["l-1"] });
  }
  manual("p-paylater-b", "2026-12", 1730000);
  manual("p-thr", "2027-03", 5000000);
  cells.push({ platformId: "p-cair", bulan: "2026-12", manual: 0, loan: 15000000, loanIds: ["l-1"] });
  return cells;
}

export function makeTransactions(): Transaction[] {
  const t = (id: string, tanggal: string, bulan: string, platformId: string, platformName: string, jenis: Transaction["jenis"], nominal: number, keterangan: string | null): Transaction => ({
    id, tanggal, bulanAnggaran: bulan, platformId, platformName, jenis, nominal, keterangan, createdAt: `${tanggal}T09:00:00+07:00`, updatedAt: `${tanggal}T09:00:00+07:00`,
  });
  return [
    t("t-f1", "2026-11-28", "2026-12", "p-gaji", "Gaji", "pemasukan", 9000000, null),
    t("t-f2", "2026-11-25", "2026-11", "p-kos", "Kos", "pengeluaran_rutin", 2000000, "Kos November"),
    t("t-f3", "2026-11-20", "2026-11", "p-paylater-a", "Paylater A", "cicilan_utang", 2000000, "Bayar sebagian"),
    t("t-f4", "2026-11-20", "2026-11", "p-hidup", "Biaya hidup", "pengeluaran_rutin", 450000, "Makan dan transport"),
    t("t-f5", "2026-11-12", "2026-11", "p-paylater-b", "Paylater B", "cicilan_utang", 1730000, null),
    t("t-f6", "2026-11-03", "2026-11", "p-paylater-c", "Paylater C", "cicilan_utang", 1000000, null),
  ];
}
