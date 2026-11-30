import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { describe, expect, it, vi } from "vitest";
import { server } from "@/mocks/server";
import { renderWithClient } from "@/test/render";
import { Sidebar } from "./sidebar";

const replace = vi.fn();
vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace }),
  usePathname: () => "/",
}));

describe("Sidebar", () => {
  it("offers per-device logout on desktop", async () => {
    let called = false;
    server.use(
      http.post("*/api/auth/logout", () => {
        called = true;
        return new HttpResponse(null, { status: 204 });
      }),
    );
    renderWithClient(<Sidebar />);
    await userEvent.setup().click(screen.getByRole("button", { name: "Keluar dari perangkat ini" }));
    await waitFor(() => expect(replace).toHaveBeenCalledWith("/login"));
    expect(called).toBe(true);
  });
});
