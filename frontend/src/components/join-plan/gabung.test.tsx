import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { server } from "@/mocks/server";
import { renderWithClient } from "@/test/render";
import { GabungView } from "./gabung-view";

const push = vi.fn();
vi.mock("next/navigation", () => ({ useRouter: () => ({ push, replace: vi.fn() }) }));

const INVALID = "Kode undangan tidak valid, sudah tidak berlaku, atau email akunmu belum diundang.";
const preview = { nama: "Liburan Bali", emoji: "🏝️", warna: "#22C55E", pengundang: "Ani", sudahBergabung: false, joinPlanId: null };
const problem = (status: number, code: string, detail: string) =>
  HttpResponse.json({ status, code, title: detail, detail }, { status, headers: { "Content-Type": "application/problem+json" } });

function mockPreview(body: Record<string, unknown> = preview) {
  server.use(http.get("*/api/gabung/:kode", () => HttpResponse.json(body)));
}

beforeEach(() => push.mockClear());

describe("GabungView", () => {
  it("preview shows pengundang, nama, emoji and no amounts", async () => {
    mockPreview();
    renderWithClient(<GabungView kode="k7mpq2" />);
    expect(await screen.findByText("Ani mengajak kamu bergabung ke")).toBeInTheDocument();
    expect(screen.getByText("Liburan Bali")).toBeInTheDocument();
    expect(screen.getByText("🏝️")).toBeInTheDocument();
    expect(document.body.textContent).not.toContain("Rp");
  });

  it("requests the upper-cased code", async () => {
    let url = "";
    server.use(
      http.get("*/api/gabung/:kode", ({ request }) => {
        url = new URL(request.url).pathname;
        return HttpResponse.json(preview);
      }),
    );
    renderWithClient(<GabungView kode="k7mpq2" />);
    await screen.findByText("Liburan Bali");
    expect(url).toBe("/api/gabung/K7MPQ2");
  });

  it("Gabung posts and routes to /join-plan/{id}", async () => {
    mockPreview();
    let body: unknown;
    server.use(
      http.post("*/api/gabung/:kode", async ({ request }) => {
        body = await request.json();
        return HttpResponse.json({ joinPlanId: "jp-9" }, { status: 201 });
      }),
    );
    renderWithClient(<GabungView kode="K7MPQ2" />);
    await userEvent.setup().click(await screen.findByRole("button", { name: "Gabung" }));
    await waitFor(() => expect(push).toHaveBeenCalledWith("/join-plan/jp-9"));
    expect(body).toEqual({ namaTampilan: null });
  });

  it("sudahBergabung shows the notice with a link instead of the button", async () => {
    mockPreview({ ...preview, sudahBergabung: true, joinPlanId: "jp-1" });
    renderWithClient(<GabungView kode="K7MPQ2" />);
    expect(await screen.findByText("Kamu sudah bergabung.")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Buka Join Plan" })).toHaveAttribute("href", "/join-plan/jp-1");
    expect(screen.queryByRole("button", { name: "Gabung" })).not.toBeInTheDocument();
  });

  it("404 shows the generic text and a link out", async () => {
    server.use(http.get("*/api/gabung/:kode", () => problem(404, "JOIN_PLAN_INVITE_INVALID", INVALID)));
    renderWithClient(<GabungView kode="XXXXXX" />);
    expect(await screen.findByText(INVALID)).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Ke Join Plan" })).toHaveAttribute("href", "/join-plan");
    expect(screen.queryByRole("button", { name: "Gabung" })).not.toBeInTheDocument();
  });

  it("429 on preview shows the API detail without a retry button", async () => {
    const detail = "Terlalu banyak percobaan kode undangan. Coba lagi dalam beberapa menit.";
    server.use(http.get("*/api/gabung/:kode", () => problem(429, "JOIN_PLAN_RATE_LIMITED", detail)));
    renderWithClient(<GabungView kode="K7MPQ2" />);
    expect(await screen.findByText(detail)).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Coba lagi" })).not.toBeInTheDocument();
  });

  it("409 on join shows the API detail, keeps the button and does not navigate", async () => {
    mockPreview();
    server.use(http.post("*/api/gabung/:kode", () => problem(409, "JOIN_PLAN_FULL", "Join Plan ini sudah penuh (maksimal 20 anggota).")));
    renderWithClient(<GabungView kode="K7MPQ2" />);
    await userEvent.setup().click(await screen.findByRole("button", { name: "Gabung" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("Join Plan ini sudah penuh (maksimal 20 anggota).");
    expect(screen.getByRole("button", { name: "Gabung" })).toBeEnabled();
    expect(push).not.toHaveBeenCalled();
  });

  it("blank name shows the Nama tampilan field, requires it and sends it trimmed", async () => {
    mockPreview();
    server.use(http.get("*/api/auth/me", () => HttpResponse.json({ user: { id: "u1", email: "a@b.co", name: "" }, sessionId: "s" })));
    let body: unknown;
    server.use(
      http.post("*/api/gabung/:kode", async ({ request }) => {
        body = await request.json();
        return HttpResponse.json({ joinPlanId: "jp-2" }, { status: 201 });
      }),
    );
    renderWithClient(<GabungView kode="K7MPQ2" />);
    const user = userEvent.setup();
    const field = await screen.findByLabelText("Nama tampilan");
    expect(screen.getByText("Nama ini terlihat oleh anggota lain.")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Gabung" })).toBeDisabled();
    await user.type(field, "  Budi ");
    await user.click(screen.getByRole("button", { name: "Gabung" }));
    await waitFor(() => expect(push).toHaveBeenCalledWith("/join-plan/jp-2"));
    expect(body).toEqual({ namaTampilan: "Budi" });
  });

  it("400 on namaTampilan shows the field error and keeps the input", async () => {
    mockPreview();
    server.use(
      http.get("*/api/auth/me", () => HttpResponse.json({ user: { id: "u1", email: "a@b.co", name: "" }, sessionId: "s" })),
      http.post("*/api/gabung/:kode", () =>
        HttpResponse.json(
          { status: 400, code: "VALIDATION_FAILED", title: "Data tidak valid.", errors: { namaTampilan: ["Nama maksimal 100 karakter."] } },
          { status: 400, headers: { "Content-Type": "application/problem+json" } },
        ),
      ),
    );
    renderWithClient(<GabungView kode="K7MPQ2" />);
    const user = userEvent.setup();
    await user.type(await screen.findByLabelText("Nama tampilan"), "Budi");
    await user.click(screen.getByRole("button", { name: "Gabung" }));
    expect(await screen.findByText("Nama maksimal 100 karakter.")).toBeInTheDocument();
    expect(screen.getByLabelText("Nama tampilan")).toHaveValue("Budi");
  });

  it("does not show the name field when the user already has a name", async () => {
    mockPreview();
    renderWithClient(<GabungView kode="K7MPQ2" />);
    await screen.findByRole("button", { name: "Gabung" });
    expect(screen.queryByLabelText("Nama tampilan")).not.toBeInTheDocument();
  });

  it("double click sends one join request", async () => {
    mockPreview();
    let calls = 0;
    let release!: () => void;
    const gate = new Promise<void>((r) => (release = r));
    server.use(
      http.post("*/api/gabung/:kode", async () => {
        calls += 1;
        await gate;
        return HttpResponse.json({ joinPlanId: "jp-3" }, { status: 201 });
      }),
    );
    renderWithClient(<GabungView kode="K7MPQ2" />);
    await userEvent.setup().dblClick(await screen.findByRole("button", { name: "Gabung" }));
    release();
    await waitFor(() => expect(push).toHaveBeenCalledTimes(1));
    expect(calls).toBe(1);
  });

  it("joining patches the cached preview instead of refetching it", async () => {
    let previews = 0;
    server.use(
      http.get("*/api/gabung/:kode", () => {
        previews += 1;
        return HttpResponse.json(preview);
      }),
      http.post("*/api/gabung/:kode", () => HttpResponse.json({ joinPlanId: "jp-9" }, { status: 201 })),
    );
    renderWithClient(<GabungView kode="K7MPQ2" />);
    await userEvent.setup().click(await screen.findByRole("button", { name: "Gabung" }));
    expect(await screen.findByText("Kamu sudah bergabung.")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Buka Join Plan" })).toHaveAttribute("href", "/join-plan/jp-9");
    await new Promise((r) => setTimeout(r, 100));
    expect(previews).toBe(1);
  });
});
