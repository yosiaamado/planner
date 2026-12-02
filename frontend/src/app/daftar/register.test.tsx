import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { NextRequest } from "next/server";
import { beforeEach, describe, expect, it, vi } from "vitest";
import LoginPage from "@/app/login/page";
import { proxy } from "@/proxy";
import { server } from "@/mocks/server";
import { renderWithClient } from "@/test/render";
import RegisterPage from "./page";

const replace = vi.fn();
let search = "";
vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace }),
  useSearchParams: () => new URLSearchParams(search),
}));

async function fill(email: string, password: string) {
  const user = userEvent.setup();
  await user.type(screen.getByLabelText("Email"), email);
  await user.type(screen.getByLabelText("Password"), password);
  return user;
}

beforeEach(() => {
  replace.mockClear();
  search = "";
});

describe("daftar", () => {
  it("submits valid data and redirects to / (honeypot sent as website, name omitted when empty)", async () => {
    let body: Record<string, unknown> = {};
    server.use(
      http.post("*/api/auth/register", async ({ request }) => {
        body = (await request.json()) as Record<string, unknown>;
        return HttpResponse.json({ user: { id: "u1", email: "baru@example.com", name: "baru" } }, { status: 201 });
      }),
    );
    renderWithClient(<RegisterPage />);
    const user = await fill("baru@example.com", "password-panjang");
    await user.click(screen.getByRole("button", { name: "Daftar" }));
    await waitFor(() => expect(replace).toHaveBeenCalledWith("/"));
    expect(body).toEqual({ email: "baru@example.com", password: "password-panjang", website: "" });
  });

  it("after register redirects to a safe next and ignores an external one", async () => {
    search = "next=/gabung/K7MPQ2";
    const { unmount } = renderWithClient(<RegisterPage />);
    let user = await fill("baru@example.com", "password-panjang");
    await user.click(screen.getByRole("button", { name: "Daftar" }));
    await waitFor(() => expect(replace).toHaveBeenCalledWith("/gabung/K7MPQ2"));
    unmount();

    replace.mockClear();
    search = "next=//evil.example";
    renderWithClient(<RegisterPage />);
    user = await fill("baru@example.com", "password-panjang");
    await user.click(screen.getByRole("button", { name: "Daftar" }));
    await waitFor(() => expect(replace).toHaveBeenCalledWith("/"));
  });

  it("Masuk links keep next", async () => {
    search = "next=/gabung/K7MPQ2";
    renderWithClient(<RegisterPage />);
    expect(screen.getByRole("link", { name: "Masuk" })).toHaveAttribute("href", "/login?next=%2Fgabung%2FK7MPQ2");
    const user = await fill("terdaftar@example.com", "password-panjang");
    await user.click(screen.getByRole("button", { name: "Daftar" }));
    expect(await screen.findByRole("link", { name: "Masuk di sini" })).toHaveAttribute("href", "/login?next=%2Fgabung%2FK7MPQ2");
  });

  it("disables submit until email and password are filled and shows the length hint", async () => {
    renderWithClient(<RegisterPage />);
    const submit = screen.getByRole("button", { name: "Daftar" });
    expect(submit).toBeDisabled();
    expect(screen.getByText(/minimal 10 karakter/i)).toBeInTheDocument();
    await fill("baru@example.com", "x");
    expect(submit).toBeEnabled();
  });

  it("shows the email-taken alert with a link to /login on 409", async () => {
    renderWithClient(<RegisterPage />);
    const user = await fill("terdaftar@example.com", "password-panjang");
    await user.click(screen.getByRole("button", { name: "Daftar" }));
    const alert = await screen.findByRole("alert");
    expect(alert).toHaveTextContent("sudah terdaftar");
    expect(screen.getByRole("link", { name: "Masuk di sini" })).toHaveAttribute("href", "/login");
    expect(replace).not.toHaveBeenCalled();
  });

  it("shows the rate limit alert on 429", async () => {
    renderWithClient(<RegisterPage />);
    const user = await fill("spam@example.com", "password-panjang");
    await user.click(screen.getByRole("button", { name: "Daftar" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("Terlalu banyak percobaan daftar");
    expect(screen.getByRole("alert")).toHaveTextContent("60 menit");
  });

  it("shows the password message under the field on 400", async () => {
    renderWithClient(<RegisterPage />);
    const user = await fill("baru@example.com", "pendek");
    await user.click(screen.getByRole("button", { name: "Daftar" }));
    expect(await screen.findByText("Password minimal 10 karakter.")).toBeInTheDocument();
    expect(screen.getByLabelText("Password")).toHaveAttribute("aria-invalid", "true");
  });

  it("renders a hidden honeypot and sends its value as website", async () => {
    let body: Record<string, unknown> = {};
    server.use(
      http.post("*/api/auth/register", async ({ request }) => {
        body = (await request.json()) as Record<string, unknown>;
        return HttpResponse.json({ user: { id: "u1", email: "a@b.co", name: "a" } }, { status: 201 });
      }),
    );
    const { container } = renderWithClient(<RegisterPage />);
    const honeypot = container.querySelector<HTMLInputElement>('input[name="website"]')!;
    expect(honeypot).toBeInTheDocument();
    expect(honeypot).toHaveAttribute("tabindex", "-1");
    expect(honeypot).toHaveAttribute("autocomplete", "off");
    expect(honeypot.closest('[aria-hidden="true"]')).not.toBeNull();
    expect(screen.queryByRole("textbox", { name: /jangan diisi/i })).not.toBeInTheDocument();

    const user = await fill("baru@example.com", "password-panjang");
    await user.type(honeypot, "bot.example");
    await user.click(screen.getByRole("button", { name: "Daftar" }));
    await waitFor(() => expect(body.website).toBe("bot.example"));
  });

  it("sends one request on double submit and trims email and name", async () => {
    let calls = 0;
    let body: Record<string, unknown> = {};
    let release!: () => void;
    const gate = new Promise<void>((r) => (release = r));
    server.use(
      http.post("*/api/auth/register", async ({ request }) => {
        calls += 1;
        body = (await request.json()) as Record<string, unknown>;
        await gate;
        return HttpResponse.json({ user: { id: "u1", email: "baru@example.com", name: "Budi" } }, { status: 201 });
      }),
    );
    renderWithClient(<RegisterPage />);
    const user = await fill("  baru@example.com ", "password-panjang");
    await user.type(screen.getByLabelText("Nama (opsional)"), "  Budi ");
    await user.dblClick(screen.getByRole("button", { name: "Daftar" }));
    expect(await screen.findByRole("button", { name: "Memproses…" })).toBeDisabled();
    release();
    await waitFor(() => expect(replace).toHaveBeenCalledTimes(1));
    expect(calls).toBe(1);
    expect(body).toMatchObject({ email: "baru@example.com", name: "Budi" });
  });

  it("shows email field error under Email on 400 and no generic alert", async () => {
    server.use(
      http.post("*/api/auth/register", () =>
        HttpResponse.json(
          { status: 400, code: "VALIDATION_FAILED", title: "Data tidak valid.", errors: { email: ["Format email tidak valid."] } },
          { status: 400, headers: { "Content-Type": "application/problem+json" } },
        ),
      ),
    );
    renderWithClient(<RegisterPage />);
    const user = await fill("bukan-email", "password-panjang");
    await user.click(screen.getByRole("button", { name: "Daftar" }));
    expect(await screen.findByText("Format email tidak valid.")).toBeInTheDocument();
    expect(screen.queryByRole("alert")).toBeNull();
  });

  it("shows a generic alert for honeypot-style 400 without field errors", async () => {
    server.use(
      http.post("*/api/auth/register", () =>
        HttpResponse.json(
          { status: 400, code: "VALIDATION_FAILED", title: "Pendaftaran tidak dapat diproses." },
          { status: 400, headers: { "Content-Type": "application/problem+json" } },
        ),
      ),
    );
    renderWithClient(<RegisterPage />);
    const user = await fill("baru@example.com", "password-panjang");
    await user.click(screen.getByRole("button", { name: "Daftar" }));
    expect(await screen.findByRole("alert")).toBeInTheDocument();
    expect(replace).not.toHaveBeenCalled();
  });

  it("links login to /daftar and the proxy does not redirect /daftar", () => {
    renderWithClient(<LoginPage />);
    expect(screen.getByRole("link", { name: "Daftar" })).toHaveAttribute("href", "/daftar");
    const res = proxy(new NextRequest("http://localhost/daftar"));
    expect(res.status).toBe(200);
    expect(res.headers.get("location")).toBeNull();
  });
});
