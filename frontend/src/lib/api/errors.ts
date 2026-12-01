export class ApiError extends Error {
  status: number;
  code: string;
  detail: string;
  errors?: Record<string, string[]>;
  extra: Record<string, unknown>;

  constructor(init: { status: number; code: string; detail: string; errors?: Record<string, string[]>; extra?: Record<string, unknown> }) {
    super(init.detail || init.code);
    this.name = "ApiError";
    this.status = init.status;
    this.code = init.code;
    this.detail = init.detail;
    this.errors = init.errors;
    this.extra = init.extra ?? {};
  }
}

const KNOWN = new Set(["type", "title", "status", "detail", "instance", "code", "traceId", "errors"]);

export function problemToError(status: number, body: unknown): ApiError {
  if (body && typeof body === "object") {
    const b = body as Record<string, unknown>;
    const extra: Record<string, unknown> = {};
    for (const k of Object.keys(b)) if (!KNOWN.has(k)) extra[k] = b[k];
    return new ApiError({
      status,
      code: typeof b.code === "string" ? b.code : "UNKNOWN",
      detail: typeof b.detail === "string" ? b.detail : typeof b.title === "string" ? b.title : "Terjadi kesalahan.",
      errors: b.errors as Record<string, string[]> | undefined,
      extra,
    });
  }
  return new ApiError({ status, code: "UNKNOWN", detail: "Terjadi kesalahan pada server. Coba lagi." });
}

export function retryMinutes(seconds: number): number {
  return Math.max(1, Math.ceil(seconds / 60));
}

export function describeError(e: unknown): string {
  if (e instanceof ApiError) {
    if (e.code === "OFFLINE") return "Anda sedang offline. Sambungkan internet untuk menyimpan.";
    if (e.code === "LOGIN_LOCKED") {
      return `Terlalu banyak percobaan login. Coba lagi dalam ${retryMinutes(Number(e.extra.retryAfterSeconds ?? 60))} menit.`;
    }
    if (e.code === "REGISTER_RATE_LIMITED") {
      return `Terlalu banyak percobaan daftar dari jaringan ini. Coba lagi dalam ${retryMinutes(Number(e.extra.retryAfterSeconds ?? 3600))} menit.`;
    }
    if (e.code === "EMAIL_TAKEN") return "Email ini sudah terdaftar. Silakan masuk.";
    return e.detail;
  }
  return "Tidak dapat terhubung ke server. Periksa koneksi Anda.";
}
