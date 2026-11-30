import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { resetMockState } from "@/mocks/handlers/state";
import { server } from "@/mocks/server";
import { renderWithClient } from "@/test/render";
import { DevicesList } from "./devices-list";

const replace = vi.fn();
vi.mock("next/navigation", () => ({ useRouter: () => ({ replace }) }));

beforeEach(() => {
  server.events.removeAllListeners();
  resetMockState();
  replace.mockClear();
});

describe("DevicesList", () => {
  it("marks the current session and explains the same-browser rule", async () => {
    renderWithClient(<DevicesList />);
    const items = await screen.findAllByRole("listitem");
    expect(within(items[0]).getByText("Perangkat ini")).toBeInTheDocument();
    expect(within(items[0]).queryByRole("button")).not.toBeInTheDocument();
    expect(screen.getByText(/Tab di browser yang sama berbagi satu sesi/)).toBeInTheDocument();
  });

  it("revokes another device with DELETE after confirmation and refreshes the list", async () => {
    const user = userEvent.setup();
    const deleted: string[] = [];
    server.events.on("request:start", ({ request }) => {
      if (request.method === "DELETE") deleted.push(new URL(request.url).pathname);
    });
    renderWithClient(<DevicesList />);
    await user.click(await screen.findByRole("button", { name: "Keluarkan Chrome · Android" }));
    await user.click(screen.getByRole("button", { name: "Ya, keluarkan" }));
    await waitFor(() => expect(deleted).toEqual(["/api/sessions/s-2"]));
    await waitFor(() => expect(screen.queryByText("Chrome · Android")).not.toBeInTheDocument());
  });

  it("treats an already revoked device (404) as gone and refetches", async () => {
    const user = userEvent.setup();
    server.use(
      http.delete("*/api/sessions/:id", () =>
        HttpResponse.json({ status: 404, code: "NOT_FOUND", detail: "x" }, { status: 404, headers: { "Content-Type": "application/problem+json" } }),
      ),
    );
    renderWithClient(<DevicesList />);
    await user.click(await screen.findByRole("button", { name: "Keluarkan Safari · iPhone" }));
    await user.click(screen.getByRole("button", { name: "Ya, keluarkan" }));
    await waitFor(() => expect(screen.queryByRole("button", { name: "Ya, keluarkan" })).not.toBeInTheDocument());
  });

  it("logs out of all devices and goes to /login", async () => {
    const user = userEvent.setup();
    renderWithClient(<DevicesList />);
    await user.click(await screen.findByRole("button", { name: "Keluar dari semua perangkat" }));
    await user.click(screen.getByRole("button", { name: "Ya, keluar semua" }));
    await waitFor(() => expect(replace).toHaveBeenCalledWith("/login"));
  });
});
