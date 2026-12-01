import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it } from "vitest";
import { dailyMock, resetDailyMock } from "@/mocks/handlers/daily";
import { renderWithClient } from "@/test/render";
import { CategoryManager } from "./category-manager";

beforeEach(() => resetDailyMock());

describe("CategoryManager", () => {
  it("adds a category", async () => {
    const user = userEvent.setup();
    renderWithClient(<CategoryManager />);
    await user.click(await screen.findByRole("button", { name: "Tambah" }));
    await user.type(screen.getByLabelText("Nama"), "Kopi");
    await user.click(screen.getByRole("radio", { name: "Ikon coffee" }));
    await user.click(screen.getByRole("button", { name: "Simpan" }));
    await waitFor(() => expect(dailyMock.categories.some((c) => c.name === "Kopi" && c.icon === "coffee" && c.kind === "expense")).toBe(true));
    expect(await screen.findByText("Kopi")).toBeInTheDocument();
  });

  it("renames a category", async () => {
    const user = userEvent.setup();
    renderWithClient(<CategoryManager />);
    await user.click(await screen.findByRole("button", { name: "Ubah Hiburan" }));
    const name = screen.getByLabelText("Nama");
    await user.clear(name);
    await user.type(name, "Nongkrong");
    await user.click(screen.getByRole("button", { name: "Simpan" }));
    await waitFor(() => expect(dailyMock.categories.find((c) => c.id === "c-hiburan")?.name).toBe("Nongkrong"));
  });

  it("shows the duplicate-name error inline and keeps the sheet open", async () => {
    const user = userEvent.setup();
    renderWithClient(<CategoryManager />);
    await user.click(await screen.findByRole("button", { name: "Tambah" }));
    await user.type(screen.getByLabelText("Nama"), "makan");
    await user.click(screen.getByRole("button", { name: "Simpan" }));
    expect(await screen.findByText("Nama kategori sudah dipakai.")).toBeInTheDocument();
    expect(screen.getByLabelText("Nama")).toHaveValue("makan");
  });

  it("archives and restores", async () => {
    const user = userEvent.setup();
    renderWithClient(<CategoryManager />);
    await user.click(await screen.findByRole("button", { name: "Arsipkan Lainnya" }));
    await waitFor(() => expect(dailyMock.categories.find((c) => c.id === "c-lainnya")?.isArchived).toBe(true));
    await user.click(await screen.findByRole("button", { name: "Pulihkan Lainnya" }));
    await waitFor(() => expect(dailyMock.categories.find((c) => c.id === "c-lainnya")?.isArchived).toBe(false));
  });

  it("moves a category down and sends the full order", async () => {
    const user = userEvent.setup();
    renderWithClient(<CategoryManager />);
    await user.click(await screen.findByRole("button", { name: "Turunkan Makan" }));
    await waitFor(() => {
      const order = dailyMock.categories.filter((c) => c.kind === "expense").sort((a, b) => a.sortOrder - b.sortOrder).map((c) => c.id);
      expect(order.slice(0, 2)).toEqual(["c-transport", "c-makan"]);
    });
    await user.click(await screen.findByRole("button", { name: "Naikkan Makan" }));
    await waitFor(() => expect(dailyMock.categories.find((c) => c.id === "c-makan")?.sortOrder).toBe(1));
  });

  it("only offers income categories on the Pemasukan tab", async () => {
    const user = userEvent.setup();
    renderWithClient(<CategoryManager />);
    await screen.findByText("Makan");
    await user.click(screen.getByRole("radio", { name: "Pemasukan" }));
    expect(screen.queryByText("Makan")).not.toBeInTheDocument();
    expect(screen.getByText("Pemasukan", { selector: "p" })).toBeInTheDocument();
  });
});
