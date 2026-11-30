import type { Loan, LoanScheduleRow } from "@/lib/api/loans";
import { addMonths } from "@/lib/month";

export type StoredLoan = Omit<Loan, "metrics" | "schedule">;

export function makeStoredLoans(): StoredLoan[] {
  return [
    {
      id: "l-1", nama: "Pinjaman 15 jt", tipe: "institusi", status: "aktif", pokok: 16000000, cair: 15000000, bulanCair: "2026-12",
      cicilan: 1500000, tenorBulan: 12, bulanCicilanPertama: "2027-01", totalKembali: null, jadwalKembali: null,
      platformCairId: "p-cair", platformCicilanId: "p-loan1", catatan: null,
    },
    {
      id: "l-2", nama: "Pinjam ke teman", tipe: "pribadi", status: "rencana", pokok: null, cair: 3000000, bulanCair: "2026-12",
      cicilan: null, tenorBulan: null, bulanCicilanPertama: null, totalKembali: 3600000, jadwalKembali: [{ bulan: "2027-02", nominal: 3600000 }],
      platformCairId: "p-teman-in", platformCicilanId: "p-teman-out", catatan: "Dari teman kantor",
    },
  ];
}

function irr(cair: number, cicilan: number, n: number): number {
  if (cicilan * n <= cair) return 0;
  const f = (r: number) => {
    let s = -cair;
    for (let t = 1; t <= n; t++) s += cicilan / Math.pow(1 + r, t);
    return s;
  };
  let lo = 0;
  let hi = 1;
  while (f(hi) > 0 && hi < 1e6) hi *= 2;
  for (let i = 0; i < 200 && hi - lo >= 1e-12; i++) {
    const mid = (lo + hi) / 2;
    if (f(mid) > 0) lo = mid;
    else hi = mid;
  }
  return lo;
}

export function toLoan(s: StoredLoan): Loan {
  const rows: { bulan: string; nominal: number }[] =
    s.tipe === "institusi"
      ? Array.from({ length: s.tenorBulan ?? 0 }, (_, i) => ({ bulan: addMonths(s.bulanCicilanPertama as string, i), nominal: s.cicilan as number }))
      : [...(s.jadwalKembali ?? [])].sort((a, b) => a.bulan.localeCompare(b.bulan));
  const total = rows.reduce((a, r) => a + r.nominal, 0);
  let paid = 0;
  const hasPlan = s.status === "aktif" || s.status === "lunas";
  const schedule: LoanScheduleRow[] = rows.map((r) => {
    paid += r.nominal;
    return { bulan: r.bulan, nominal: r.nominal, sisaUtangSetelah: total - paid, billStatus: hasPlan ? (s.status === "lunas" ? "lunas" : "belum_bayar") : null };
  });
  const monthly = s.tipe === "institusi" ? irr(s.cair, s.cicilan as number, s.tenorBulan as number) : null;
  return {
    ...s,
    metrics: {
      totalDibayar: total,
      biayaPinjaman: total - s.cair,
      potonganAwal: s.tipe === "institusi" ? (s.pokok as number) - s.cair : null,
      bungaEfektifBulanan: monthly,
      bungaEfektifTahunan: monthly === null ? null : Math.pow(1 + monthly, 12) - 1,
      bulanTerakhir: rows.length ? rows[rows.length - 1].bulan : s.bulanCair,
    },
    schedule,
  };
}
