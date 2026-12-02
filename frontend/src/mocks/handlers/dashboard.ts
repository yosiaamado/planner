import { http, HttpResponse } from "msw";
import { ledger } from "./savings";
import { state } from "./state";

export const dashboardHandlers = [
  http.get("*/api/dashboard", () => {
    const saldoTabungan = ledger().saldo;
    const saldoUtama = state.dashboard.saldoSekarang;
    return HttpResponse.json({ ...state.dashboard, tabungan: { ...state.dashboard.tabungan, saldoUtama, saldoTabungan, totalAset: saldoUtama + saldoTabungan } });
  }),
];
