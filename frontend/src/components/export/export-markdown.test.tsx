import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { toast } from "sonner";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { SAMPLE_AI_MARKDOWN } from "@/mocks/handlers/export";
import { server } from "@/mocks/server";
import { renderWithClient } from "@/test/render";
import { ExportMarkdownCard } from "./export-markdown-card";

vi.mock("sonner", () => ({ toast: { success: vi.fn(), error: vi.fn() } }));

let writeText: ReturnType<typeof vi.fn>;
beforeEach(() => {
  vi.mocked(toast.success).mockClear();
  vi.mocked(toast.error).mockClear();
  writeText = vi.fn().mockResolvedValue(undefined);
});
afterEach(() => {
  vi.unstubAllGlobals();
});

function stubClipboard(value: unknown) {
  Object.defineProperty(navigator, "clipboard", { configurable: true, value });
}

describe("ExportMarkdownCard", () => {
  it("downloads through the ai-context.md endpoint", () => {
    renderWithClient(<ExportMarkdownCard />);
    const link = screen.getByRole("link", { name: /Unduh Markdown untuk AI/ });
    expect(link).toHaveAttribute("href", "/api/export/ai-context.md");
    expect(link).toHaveAttribute("download");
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
