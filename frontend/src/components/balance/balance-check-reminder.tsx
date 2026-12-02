import { Scale } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Card } from "@/components/ui/card";
import type { Dashboard } from "@/lib/api/dashboard";
import { shouldRemindBalanceCheck } from "@/lib/balance-check";

export function BalanceCheckReminder({ d, onAdjust }: { d: Dashboard; onAdjust: () => void }) {
  if (!shouldRemindBalanceCheck(d.today, d.tanggalBatasGaji, d.penyesuaianTerakhir)) return null;
  return (
    <Card tone="flat" aria-labelledby="balance-check-title" className="flex flex-wrap items-center justify-between gap-x-6 gap-y-3 py-4 sm:py-4">
      <div className="flex min-w-0 items-start gap-3">
        <span className="flex size-10 shrink-0 items-center justify-center rounded-2xl bg-accent-soft text-accent-text">
          <Scale className="size-5" aria-hidden />
        </span>
        <div className="min-w-0">
          <h2 id="balance-check-title" className="text-base font-semibold tracking-tight">
            Cek saldo sebelum gajian
          </h2>
          <p className="text-sm text-muted">Samakan saldo di aplikasi dengan saldo rekening supaya proyeksi memakai angka yang benar.</p>
        </div>
      </div>
      <Button onClick={onAdjust}>Sesuaikan saldo</Button>
    </Card>
  );
}
