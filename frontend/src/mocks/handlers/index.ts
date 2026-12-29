import { accountHandlers } from "./account";
import { authHandlers } from "./auth";
import { balanceAdjustmentsHandlers } from "./balance-adjustments";
import { billsHandlers } from "./bills";
import { dailyHandlers } from "./daily";
import { dailyReportsHandlers } from "./daily-reports";
import { dashboardHandlers } from "./dashboard";
import { exportHandlers } from "./export";
import { fixedCostsHandlers } from "./fixed-costs";
import { historyHandlers } from "./history";
import { joinPlanHandlers } from "./join-plans";
import { livingCostHandlers } from "./living-cost";
import { loansHandlers } from "./loans";
import { notificationHandlers } from "./notifications";
import { plansHandlers } from "./plans";
import { savingsHandlers } from "./savings";
import { platformsHandlers } from "./platforms";
import { settingsHandlers } from "./settings";
import { simulationHandlers } from "./simulation";
import { summaryHandlers } from "./summary";
import { transactionsHandlers } from "./transactions";

export const handlers = [
  ...authHandlers,
  ...accountHandlers,
  ...settingsHandlers,
  ...dashboardHandlers,
  ...transactionsHandlers,
  ...platformsHandlers,
  ...billsHandlers,
  ...plansHandlers,
  ...fixedCostsHandlers,
  ...loansHandlers,
  ...summaryHandlers,
  ...simulationHandlers,
  ...historyHandlers,
  ...exportHandlers,
  ...dailyHandlers,
  ...dailyReportsHandlers,
  ...balanceAdjustmentsHandlers,
  ...savingsHandlers,
  ...livingCostHandlers,
  ...joinPlanHandlers,
  ...notificationHandlers,
];
