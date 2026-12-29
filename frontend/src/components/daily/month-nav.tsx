"use client";

import { ChevronLeft, ChevronRight } from "lucide-react";
import { useEffect } from "react";
import { usePathname, useRouter, useSearchParams } from "next/navigation";
import { Button } from "@/components/ui/button";
import { IconButton } from "@/components/ui/icon-button";
import { MonthPicker } from "@/components/ui/month-picker";
import { useSettings } from "@/lib/api/settings";
import type { Month } from "@/lib/api/types";
import { addMonths, clampMonth, monthBounds } from "@/lib/month";
import { useCurrentMonth } from "@/lib/use-current-month";

const MONTH_RE = /^\d{4}-(0[1-9]|1[0-2])$/;

// Plausible years only: monthBounds() needs settings, which may still be loading when the first request fires.
const SANE_MIN = "2000-01";
const SANE_MAX = "2200-12";

export function parseBulanParam(raw: string | null, fallback: Month, bounds?: { min: Month; max: Month }): Month {
  if (!raw || !MONTH_RE.test(raw)) return fallback;
  if (bounds) return clampMonth(raw, bounds.min, bounds.max);
  return raw >= SANE_MIN && raw <= SANE_MAX ? raw : fallback;
}

export function useBulanParam() {
  const router = useRouter();
  const pathname = usePathname();
  const params = useSearchParams();
  const settings = useSettings();
  const { month: current, ready } = useCurrentMonth();
  const bounds = settings.data ? monthBounds(settings.data.bulanMulaiRencana) : undefined;
  const raw = params.get("bulan");
  const bulan = parseBulanParam(raw, current, bounds);
  const minB = bounds?.min;
  const maxB = bounds?.max;

  useEffect(() => {
    if (!minB || !maxB || raw === null || raw === bulan) return;
    router.replace(bulan === current ? pathname : `${pathname}?bulan=${bulan}`, { scroll: false });
  }, [minB, maxB, raw, bulan, current, pathname, router]);

  function setBulan(m: Month) {
    router.replace(m === current ? pathname : `${pathname}?bulan=${m}`, { scroll: false });
  }
  // Without an explicit month the default depends on settings; wait so the wrong month is never fetched.
  return { bulan, current, setBulan, ready: ready || raw !== null };
}

export function MonthNav({ bulan, current, onChange }: { bulan: Month; current: Month; onChange: (m: Month) => void }) {
  const settings = useSettings();
  const bounds = settings.data ? monthBounds(settings.data.bulanMulaiRencana) : undefined;
  return (
    <div className="flex items-center gap-2">
      <IconButton label="Bulan sebelumnya" onClick={() => onChange(addMonths(bulan, -1))} disabled={bounds ? bulan <= bounds.min : false}>
        <ChevronLeft className="size-5" aria-hidden />
      </IconButton>
      <MonthPicker value={bulan} onValueChange={onChange} min={bounds?.min} max={bounds?.max} aria-label="Bulan" className="flex-1 font-semibold" />
      <IconButton label="Bulan berikutnya" onClick={() => onChange(addMonths(bulan, 1))} disabled={bounds ? bulan >= bounds.max : false}>
        <ChevronRight className="size-5" aria-hidden />
      </IconButton>
      {bulan !== current ? (
        <Button variant="secondary" className="px-3" onClick={() => onChange(current)}>
          Bulan ini
        </Button>
      ) : null}
    </div>
  );
}
