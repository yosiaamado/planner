import { http, HttpResponse } from "msw";
import type { SettingsInput } from "@/lib/api/settings";
import { state } from "./state";

export const settingsHandlers = [
  http.get("*/api/settings", () => HttpResponse.json(state.settings)),
  http.put("*/api/settings", async ({ request }) => {
    const body = (await request.json()) as SettingsInput;
    state.settings = { ...state.settings, ...body };
    return HttpResponse.json(state.settings);
  }),
];
