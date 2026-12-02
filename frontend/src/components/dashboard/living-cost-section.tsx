import { AlertTriangle, RefreshCw } from "lucide-react";
import Link from "next/link";
import { Button } from "@/components/ui/button";
import { Card } from "@/components/ui/card";
import { Skeleton } from "@/components/ui/skeleton";
import { describeError } from "@/lib/api/errors";
import { useLivingCost } from "@/lib/api/living-cost";
import { warningText } from "@/lib/living-warning";
import { LivingEstimateCard } from "./living-estimate-card";
import { LivingPacingCard } from "./living-pacing-card";

export function LivingCostCards({ index }: { index: number }) {
  const q = useLivingCost();
  if (q.isPending) {
    return (
      <>
        <Skeleton aria-busy="true" className="h-96 rounded-3xl lg:col-span-7" />
        <Skeleton className="h-96 rounded-3xl lg:col-span-5" />
      </>
    );
  }
  if (q.isError || !q.data) {
    return (
      <Card index={index} className="flex flex-wrap items-center justify-between gap-3 lg:col-span-12" aria-labelledby="living-error-title">
        <div className="min-w-0">
          <h2 id="living-error-title" className="text-base font-semibold tracking-tight">
            Biaya hidup belum bisa dimuat
          </h2>
          <p className="mt-1 text-sm text-muted">{describeError(q.error)}</p>
        </div>
        <Button variant="secondary" onClick={() => void q.refetch()} disabled={q.isFetching}>
          <RefreshCw className="size-4" aria-hidden />
          {q.isFetching ? "Memuat…" : "Coba lagi"}
        </Button>
      </Card>
    );
  }
  return (
    <>
      <LivingPacingCard pacing={q.data.pacing} index={index} />
      <LivingEstimateCard estimasi={q.data.estimasi} index={index + 1} />
    </>
  );
}

export function LivingWarningBanner() {
  const q = useLivingCost();
  const [first, ...rest] = q.data?.peringatan ?? [];
  if (!first) return null;
  return (
    <div role="status" className="flex items-start gap-3 rounded-2xl bg-warning-soft px-4 py-3 text-sm text-warning">
      <AlertTriangle className="mt-0.5 size-4 shrink-0" aria-hidden />
      <p className="min-w-0 font-medium">
        {warningText(first)}
        {rest.length > 0 ? ` Dan ${rest.length} bulan lain.` : ""}{" "}
        <Link href="/rencana" className="underline underline-offset-2">
          Lihat rencana
        </Link>
      </p>
    </div>
  );
}
