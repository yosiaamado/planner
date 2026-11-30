"use client";

import { useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Field, Select } from "@/components/ui/field";
import { ApiError, describeError } from "@/lib/api/errors";
import type { Platform } from "@/lib/api/platforms";
import { useApplyScenario, type ScenarioInput, type ScenarioResult } from "@/lib/api/simulation";
import { formatRupiah } from "@/lib/format";
import { Sheet } from "@/components/ui/sheet";

type Props = {
  open: boolean;
  onOpenChange: (o: boolean) => void;
  name: string;
  input: ScenarioInput;
  loan: ScenarioResult["loans"][number] | undefined;
  platforms: Platform[];
};

function ApplyForm({ onOpenChange, name, input, loan, platforms }: Omit<Props, "open">) {
  const cairOptions = platforms.filter((p) => p.jenis === "pemasukan_tambahan" && p.isActive);
  const cicilanOptions = platforms.filter((p) => p.jenis === "cicilan_utang" && p.isActive);
  const [cairId, setCairId] = useState((cairOptions.find((p) => /cair|pinjaman/i.test(p.name)) ?? cairOptions[0])?.id ?? "");
  const [cicilanId, setCicilanId] = useState(cicilanOptions[0]?.id ?? "");
  const [cancelExcluded, setCancelExcluded] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const apply = useApplyScenario();

  function submit(e: React.FormEvent) {
    e.preventDefault();
    setError(null);
    if (!cairId || !cicilanId) return setError("Pilih platform pencairan dan platform cicilan.");
    const withPlatforms: ScenarioInput = { ...input, loans: input.loans.map((l, i) => (i === 0 ? { ...l, platformCairId: cairId, platformCicilanId: cicilanId } : l)) };
    apply.mutate(
      { scenario: withPlatforms, loanIndexes: [0], cancelExcludedLoans: cancelExcluded },
      {
        onSuccess: (r) => {
          toast.success(r.cancelledLoanIds.length ? "Pinjaman dibuat dan pinjaman lama dibatalkan" : "Pinjaman aktif dibuat dan masuk ke rencana");
          onOpenChange(false);
        },
        onError: (err) => setError(err instanceof ApiError && err.code === "APPLY_PLATFORM_REQUIRED" ? "Pilih platform pencairan dan platform cicilan." : describeError(err)),
      },
    );
  }

  return (
    <form onSubmit={submit} className="space-y-4" noValidate>
      <div className="rounded-xl bg-surface-2 p-4 text-sm">
        <p className="font-semibold">{name}</p>
        {loan ? (
          <p className="mt-1 tabular-nums text-muted">
            Cair {formatRupiah(loan.cair)}
            {loan.cicilan > 0 ? `, cicilan ${formatRupiah(loan.cicilan)} per bulan` : ""}
          </p>
        ) : null}
        <p className="mt-2 text-muted">Pinjaman ini dibuat berstatus aktif, lalu pencairan dan cicilannya otomatis masuk ke Rencana. Anda bisa mengubah atau membatalkannya di halaman Pinjaman.</p>
      </div>

      <Field label="Platform pencairan" error={cairOptions.length === 0 ? "Belum ada platform pemasukan tambahan aktif." : undefined}>
        {(p) => (
          <Select {...p} value={cairId} onChange={(e) => setCairId(e.target.value)}>
            {cairOptions.map((pl) => (
              <option key={pl.id} value={pl.id}>
                {pl.name}
              </option>
            ))}
          </Select>
        )}
      </Field>
      <Field label="Platform cicilan" error={cicilanOptions.length === 0 ? "Belum ada platform cicilan utang aktif." : undefined}>
        {(p) => (
          <Select {...p} value={cicilanId} onChange={(e) => setCicilanId(e.target.value)}>
            {cicilanOptions.map((pl) => (
              <option key={pl.id} value={pl.id}>
                {pl.name}
              </option>
            ))}
          </Select>
        )}
      </Field>

      {input.excludeLoanIds.length > 0 ? (
        <label className="flex min-h-11 items-start gap-3 text-sm">
          <input type="checkbox" className="mt-0.5 size-5 accent-(--accent)" checked={cancelExcluded} onChange={(e) => setCancelExcluded(e.target.checked)} />
          <span>
            <span className="block font-medium">Batalkan pinjaman yang dikeluarkan dari skenario</span>
            <span className="block text-xs text-muted">{input.excludeLoanIds.length} pinjaman diubah ke status batal dan rencananya dihapus.</span>
          </span>
        </label>
      ) : null}

      {error ? (
        <p role="alert" className="text-sm font-medium text-danger">
          {error}
        </p>
      ) : null}

      <div className="flex flex-col-reverse gap-2 sm:flex-row sm:justify-end">
        <Button variant="secondary" onClick={() => onOpenChange(false)}>
          Batal
        </Button>
        <Button type="submit" disabled={apply.isPending}>
          {apply.isPending ? "Menerapkan…" : "Terapkan sebagai pinjaman aktif"}
        </Button>
      </div>
    </form>
  );
}

export function ApplySheet({ open, ...rest }: Props) {
  return (
    <Sheet open={open} onOpenChange={rest.onOpenChange} title="Terapkan skenario?" description="Simulasi biasanya tidak mengubah data. Langkah ini membuat pinjaman sungguhan.">
      {open ? <ApplyForm {...rest} /> : null}
    </Sheet>
  );
}
