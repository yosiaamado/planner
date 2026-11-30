import { http, HttpResponse } from "msw";
import { state } from "./state";

export const dashboardHandlers = [http.get("*/api/dashboard", () => HttpResponse.json(state.dashboard))];
