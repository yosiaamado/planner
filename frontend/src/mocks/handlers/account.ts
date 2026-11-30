import { http, HttpResponse } from "msw";
import { problem } from "./problem";
import { state } from "./state";

export const accountHandlers = [
  http.post("*/api/auth/change-password", async ({ request }) => {
    const body = (await request.json()) as { currentPassword: string; newPassword: string };
    if (body.currentPassword !== "password123") return problem(400, "CURRENT_PASSWORD_WRONG", "Password saat ini salah.");
    state.sessions = state.sessions.filter((s) => s.current);
    return new HttpResponse(null, { status: 204 });
  }),
  http.post("*/api/auth/logout-all", () => new HttpResponse(null, { status: 204 })),
  http.get("*/api/sessions", () => HttpResponse.json(state.sessions)),
  http.delete("*/api/sessions/:id", ({ params }) => {
    if (!state.sessions.some((s) => s.id === params.id)) return problem(404, "NOT_FOUND", "Sesi tidak ditemukan.");
    state.sessions = state.sessions.filter((s) => s.id !== params.id);
    return new HttpResponse(null, { status: 204 });
  }),
];
