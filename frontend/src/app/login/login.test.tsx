import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { server } from "@/mocks/server";
import { renderWithClient } from "@/test/render";
import LoginPage from "./page";

const replace = vi.fn();
let search = "";
vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace }),
  useSearchParams: () => new URLSearchParams(search),
}));

async function submit(email: string, password: string) {
  const user = userEvent.setup();
  await user.type(screen.getByLabelText("Email"), email);
  await user.type(screen.getByLabelText("Password"), password);
  await user.click(screen.getByRole("button", { name: "Masuk" }));
}

beforeEach(() => {
  replace.mockClear();
  search = "";
});

describe("login", () => {
  it("shows the lockout message with minutes rounded up from retryAfterSeconds", async () => {
    renderWithClient(<LoginPage />);
    await submit("terkunci@example.com", "apa-saja");
    expect(await screen.findByRole("alert")).toHaveTextContent("Terlalu banyak percobaan login. Coba lagi dalam 13 menit.");
    expect(replace).not.toHaveBeenCalled();
  });

  it("shows invalid credentials message on 401", async () => {
    renderWithClient(<LoginPage />);
    await submit("pengguna@example.com", "salah");
    expect(await screen.findByRole("alert")).toHaveTextContent("Email atau password salah.");
  });

  it("redirects to a safe next path after success and ignores external ones", async () => {
    search = "next=/rencana";
    const { unmount } = renderWithClient(<LoginPage />);
    await submit("pengguna@example.com", "password123");
    await waitFor(() => expect(replace).toHaveBeenCalledWith("/rencana"));
    unmount();

    replace.mockClear();
    search = "next=//evil.example";
    renderWithClient(<LoginPage />);
    await submit("pengguna@example.com", "password123");
    await waitFor(() => expect(replace).toHaveBeenCalledWith("/"));
  });

  it.each([
    ["tab-smuggled host", "/%09/evil.example"],
    ["newline-smuggled host", "/%0a/evil.example"],
    ["backslash host", "/%5Cevil.example"],
    ["javascript scheme", "javascript:alert(1)"],
    ["absolute url", "https://evil.example/x"],
    ["dot segment", "/.//evil.example"],
    ["double-dot segment", "/..//evil.example"],
    ["encoded dot segment", "/%2e//evil.example"],
    ["nested dot segment", "/a/..//evil.example"],
  ])("never redirects off-site for next=%s", async (_name, next) => {
    search = `next=${next}`;
    renderWithClient(<LoginPage />);
    await submit("pengguna@example.com", "password123");
    await waitFor(() => expect(replace).toHaveBeenCalledWith("/"));
  });

  it("keeps path, query and hash of a same-site next", async () => {
    search = "next=" + encodeURIComponent("/catat?bulan=2026-12#top");
    renderWithClient(<LoginPage />);
    await submit("pengguna@example.com", "password123");
    await waitFor(() => expect(replace).toHaveBeenCalledWith("/catat?bulan=2026-12#top"));
  });

  it("Daftar link keeps next and drops an unsafe one", () => {
    search = "next=/gabung/K7MPQ2";
    const { unmount } = renderWithClient(<LoginPage />);
    expect(screen.getByRole("link", { name: "Daftar" })).toHaveAttribute("href", "/daftar?next=%2Fgabung%2FK7MPQ2");
    unmount();
    search = "next=//evil.example";
    renderWithClient(<LoginPage />);
    expect(screen.getByRole("link", { name: "Daftar" })).toHaveAttribute("href", "/daftar");
  });

  it("shows a connection message when the server is unreachable", async () => {
    server.use(http.post("*/api/auth/login", () => HttpResponse.error()));
    renderWithClient(<LoginPage />);
    await submit("pengguna@example.com", "password123");
    expect(await screen.findByRole("alert")).toHaveTextContent("Tidak dapat terhubung ke server");
  });
});
