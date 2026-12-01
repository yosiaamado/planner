import { http, HttpResponse } from "msw";
import { user } from "../fixtures";

function problem(status: number, code: string, detail: string, extra: Record<string, unknown> = {}) {
  return HttpResponse.json(
    { type: `/errors/${code.toLowerCase()}`, title: detail, status, detail, code, ...extra },
    { status, headers: { "Content-Type": "application/problem+json" } },
  );
}

export const authHandlers = [
  http.post("*/api/auth/login", async ({ request }) => {
    const body = (await request.json()) as { email?: string; password?: string };
    if (body.email === "terkunci@example.com") {
      return problem(429, "LOGIN_LOCKED", "Terlalu banyak percobaan login.", { retryAfterSeconds: 742 });
    }
    if (body.email !== user.email || body.password !== "password123") {
      return problem(401, "INVALID_CREDENTIALS", "Email atau password salah.");
    }
    if (typeof document !== "undefined") document.cookie = "dp_session=mock; path=/; max-age=34560000";
    return HttpResponse.json({ user });
  }),
  http.post("*/api/auth/register", async ({ request }) => {
    const body = (await request.json()) as { email?: string; password?: string; name?: string };
    if ((body.password ?? "").length < 10) {
      return problem(400, "VALIDATION_FAILED", "Data tidak valid.", { errors: { password: ["Password minimal 10 karakter."] } });
    }
    if (body.email === "terdaftar@example.com") {
      return problem(409, "EMAIL_TAKEN", "Email ini sudah terdaftar. Silakan masuk.");
    }
    if (body.email === "spam@example.com") {
      return problem(429, "REGISTER_RATE_LIMITED", "Terlalu banyak percobaan daftar dari jaringan ini. Coba lagi nanti.", { retryAfterSeconds: 3600 });
    }
    if (typeof document !== "undefined") document.cookie = "dp_session=mock; path=/; max-age=34560000";
    return HttpResponse.json({ user: { id: "u-new", email: body.email ?? "", name: body.name || (body.email ?? "").split("@")[0] } }, { status: 201 });
  }),
  http.get("*/api/auth/me", () => HttpResponse.json({ user, sessionId: "s-1" })),
  http.post("*/api/auth/logout", () => {
    if (typeof document !== "undefined") document.cookie = "dp_session=; path=/; max-age=0";
    return new HttpResponse(null, { status: 204 });
  }),
];
