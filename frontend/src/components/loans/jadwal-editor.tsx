import { Plus, Trash2 } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Input, Select } from "@/components/ui/field";
import { formatRupiah } from "@/lib/format";
import { formatMonth } from "@/lib/month";
import { maskNominal, parseNominal } from "@/lib/nominal-input";

export type JadwalRow = { key: string; bulan: string; nominal: string };

export function jadwalTotal(rows: JadwalRow[]): number {
  return rows.reduce((a, r) => a + (parseNominal(r.nominal) ?? 0), 0);
}

export function JadwalEditor({
  rows,
  onChange,
  months,
  expectedTotal,
  error,
  nextKey,
  nextMonth,
}: {
  rows: JadwalRow[];
  onChange: (rows: JadwalRow[]) => void;
  months: string[];
  expectedTotal: number | null;
  error?: string;
  nextKey: () => string;
  nextMonth: () => string;
}) {
  const total = jadwalTotal(rows);
  const diff = expectedTotal === null ? null : total - expectedTotal;
  const patch = (key: string, p: Partial<JadwalRow>) => onChange(rows.map((r) => (r.key === key ? { ...r, ...p } : r)));

  return (
    <fieldset className="space-y-3">
      <legend className="text-sm font-medium">Jadwal pengembalian</legend>
      <ul className="space-y-2">
        {rows.map((r, i) => (
          <li key={r.key} className="flex items-center gap-2">
            <Select aria-label={`Bulan pembayaran ${i + 1}`} className="flex-1" value={r.bulan} onChange={(e) => patch(r.key, { bulan: e.target.value })}>
              {months.map((m) => (
                <option key={m} value={m}>
                  {formatMonth(m)}
                </option>
              ))}
            </Select>
            <Input aria-label={`Nominal pembayaran ${i + 1}`} inputMode="numeric" autoComplete="off" placeholder="Rp0" className="flex-1 tabular-nums" value={r.nominal} onChange={(e) => patch(r.key, { nominal: maskNominal(e.target.value) })} />
            <Button variant="ghost" className="px-3" aria-label={`Hapus pembayaran ${i + 1}`} disabled={rows.length === 1} onClick={() => onChange(rows.filter((x) => x.key !== r.key))}>
              <Trash2 className="size-4" aria-hidden />
            </Button>
          </li>
        ))}
      </ul>
      <Button variant="secondary" disabled={rows.length >= 60} onClick={() => onChange([...rows, { key: nextKey(), bulan: nextMonth(), nominal: "" }])}>
        <Plus className="size-4" aria-hidden />
        Tambah pembayaran
      </Button>
      <p role="status" className={`text-sm tabular-nums ${diff !== null && diff !== 0 ? "text-danger" : "text-muted"}`}>
        Total jadwal {formatRupiah(total)}
        {diff !== null && diff !== 0 ? ` · selisih ${diff > 0 ? "+" : "-"}${formatRupiah(Math.abs(diff))} dari total kembali` : ""}
      </p>
      {error ? <p className="text-xs font-medium text-danger">{error}</p> : null}
    </fieldset>
  );
}
