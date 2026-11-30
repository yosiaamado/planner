import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { resetMockState } from "@/mocks/handlers/state";
import { server } from "@/mocks/server";
import { renderWithClient } from "@/test/render";
import { ChangePasswordForm } from "./change-password-form";

let calls = 0;
beforeEach(() => {
  server.events.removeAllListeners();
  resetMockState();
  calls = 0;
  server.events.on("request:start", ({ request }) => {
    if (request.url.includes("change-password")) calls += 1;
  });
});

async function fill(current: string, next: string, confirm: string) {
  const user = userEvent.setup();
  renderWithClient(<ChangePasswordForm />);
  await user.type(screen.getByLabelText("Password saat ini"), current);
  await user.type(screen.getByLabelText("Password baru"), next);
  await user.type(screen.getByLabelText("Ulangi password baru"), confirm);
  await user.click(screen.getByRole("button", { name: "Ganti password" }));
}

describe("ChangePasswordForm", () => {
  it("blocks a new password shorter than 10, equal to the current one, or unconfirmed", async () => {
    await fill("password123", "pendek", "pendek");
    expect(await screen.findByText("Password baru minimal 10 karakter.")).toBeInTheDocument();
    expect(calls).toBe(0);
  });

  it("blocks a new password equal to the current one", async () => {
    await fill("password123", "password123", "password123");
    expect(await screen.findByText("Password baru harus berbeda dari yang lama.")).toBeInTheDocument();
    expect(calls).toBe(0);
  });

  it("blocks a mismatched confirmation", async () => {
    await fill("password123", "passwordbaru1", "passwordbaru2");
    expect(await screen.findByText("Konfirmasi tidak sama dengan password baru.")).toBeInTheDocument();
    expect(calls).toBe(0);
  });

  it("shows CURRENT_PASSWORD_WRONG on the current password field and keeps the input", async () => {
    await fill("salah-banget", "passwordbaru1", "passwordbaru1");
    expect(await screen.findByText("Password saat ini salah.")).toBeInTheDocument();
    expect(screen.getByLabelText("Password baru")).toHaveValue("passwordbaru1");
  });

  it("clears the fields after success", async () => {
    await fill("password123", "passwordbaru1", "passwordbaru1");
    await vi.waitFor(() => expect(screen.getByLabelText("Password saat ini")).toHaveValue(""));
    expect(calls).toBe(1);
  });

  it("shows the lockout message on 429", async () => {
    server.use(
      http.post("*/api/auth/change-password", () =>
        HttpResponse.json({ status: 429, code: "LOGIN_LOCKED", detail: "x", retryAfterSeconds: 742 }, { status: 429, headers: { "Content-Type": "application/problem+json" } }),
      ),
    );
    await fill("password123", "passwordbaru1", "passwordbaru1");
    expect(await screen.findByRole("alert")).toHaveTextContent("Coba lagi dalam 13 menit.");
  });
});
