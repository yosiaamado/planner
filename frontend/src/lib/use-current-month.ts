import { budgetMonthOf } from "./budget-month";
import { useSettings } from "./api/settings";
import type { Month } from "./api/types";
import { todayJakarta } from "./month";

const DEFAULT_CUTOFF = 25;

/** The running budget month. Until settings arrive it assumes the default payday; `ready` says when it is final. */
export function useCurrentMonth(): { month: Month; ready: boolean } {
  const settings = useSettings();
  return { month: budgetMonthOf(todayJakarta(), settings.data?.tanggalBatasGaji ?? DEFAULT_CUTOFF), ready: !settings.isPending };
}
