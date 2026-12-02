import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { toast } from "sonner";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { SAMPLE_AI_MARKDOWN } from "@/mocks/handlers/export";
import { server } from "@/mocks/server";
import { renderWithClient } from "@/test/render";
import { defaultMarkdownRanges, ExportMarkdownCard } from "./export-markdown-card";

vi.mock("sonner", () => ({ toast: { success: vi.fn(), error: vi.fn() } }));

let writeText: ReturnType<typeof vi.fn>;
beforeEach(() => {
  vi.useFakeTimers({ toFake: ["Date"] });
  vi.setSystemTime(new Date("2026-12-10T05:00:00Z"));
  vi.mocked(toast.success).mockClear();
  vi.mocked(toast.error).mockClear();
  writeText = vi.fn().mockResolvedValue(undefined);
});
afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

function stubClipboard(value: unknown) {
  Object.defineProperty(navigator, "clipboard", { configurable: true, value });
}

describe("ExportMarkdownCard", () => {
  it("defaults to the next 12 plan months and the last 3 transaction months", () => {
    expect(defaultMarkdownRanges(new Date("2026-12-10T05:00:00Z"))).toEqual({
      plan: { from: "2026-12", to: "2027-11" },
      tx: { from: "2026-10", to: "2026-12" },
    });
    // 31 Jan 20:00 UTC is already 1 Feb in Jakarta.
    expect(defaultMarkdownRanges(new Date("2027-01-31T20:00:00Z")).tx).toEqual({ from: "2026-12", to: "2027-02" });
  });

  it("downloads through the ai-context.md endpoint with both default ranges", () => {
    renderWithClient(<ExportMarkdownCard />);
    const link = screen.getByRole("link", { name: /Unduh Markdown untuk AI/ });
    expect(link).toHaveAttribute("href", "/api/export/ai-context.md?from=2026-12&to=2027-11&txFrom=2026-10&txTo=2026-12");
    expect(link).toHaveAttribute("download");
    expect(screen.getByRole("button", { name: "Rentang rencana" })).toHaveTextContent("(12 bulan)");
    expect(screen.getByRole("button", { name: "Rentang transaksi" })).toHaveTextContent("(3 bulan)");
  });

  it("uses a picked plan range for both download and copy", async () => {
    const user = userEvent.setup();
    stubClipboard({ writeText });
    let requested = "";
    server.use(
      http.get("*/api/export/ai-context.md", ({ request }) => {
        requested = new URL(request.url).search;
        return new HttpResponse(SAMPLE_AI_MARKDOWN, { headers: { "Content-Type": "text/markdown" } });
      }),
    );
    renderWithClient(<ExportMarkdownCard />);
    await user.click(screen.getByRole("button", { name: "Rentang rencana" }));
    await user.click(await screen.findByRole("button", { name: "24 bulan" }));

    expect(screen.getByRole("link", { name: /Unduh Markdown untuk AI/ })).toHaveAttribute(
      "href",
      "/api/export/ai-context.md?from=2026-12&to=2028-11&txFrom=2026-10&txTo=2026-12",
    );
    await user.click(screen.getByRole("button", { name: "Salin ke clipboard" }));
    await waitFor(() => expect(writeText).toHaveBeenCalledWith(SAMPLE_AI_MARKDOWN));
    expect(requested).toBe("?from=2026-12&to=2028-11&txFrom=2026-10&txTo=2026-12");
  });

  it("copies the same markdown and toasts Disalin", async () => {
    const user = userEvent.setup();
    stubClipboard({ writeText });
    renderWithClient(<ExportMarkdownCard />);
    await user.click(screen.getByRole("button", { name: "Salin ke clipboard" }));
    await waitFor(() => expect(writeText).toHaveBeenCalledWith(SAMPLE_AI_MARKDOWN));
    expect(toast.success).toHaveBeenCalledWith("Disalin");
    expect(await screen.findByRole("button", { name: "Tersalin" })).toBeInTheDocument();
  });

  it("reports a failed request instead of claiming success", async () => {
    const user = userEvent.setup();
    stubClipboard({ writeText });
    server.use(http.get("*/api/export/ai-context.md", () => HttpResponse.json({ code: "VALIDATION_FAILED", detail: "Rentang tidak valid." }, { status: 400 })));
    renderWithClient(<ExportMarkdownCard />);
    await user.click(screen.getByRole("button", { name: "Salin ke clipboard" }));
    await waitFor(() => expect(toast.error).toHaveBeenCalledWith(expect.stringContaining("Rentang tidak valid.")));
    expect(writeText).not.toHaveBeenCalled();
    expect(toast.success).not.toHaveBeenCalled();
    expect(screen.getByRole("button", { name: "Salin ke clipboard" })).toBeEnabled();
  });

  it("tells the user when the browser has no clipboard", async () => {
    const user = userEvent.setup();
    stubClipboard(undefined);
    renderWithClient(<ExportMarkdownCard />);
    await user.click(screen.getByRole("button", { name: "Salin ke clipboard" }));
    await waitFor(() => expect(toast.error).toHaveBeenCalledWith(expect.stringContaining("Unduh berkasnya")));
  });
});
