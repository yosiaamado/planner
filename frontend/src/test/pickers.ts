import { screen, within } from "@testing-library/react";
import type { UserEvent } from "@testing-library/user-event";
import { MONTH_NAMES_ID, formatMonth } from "@/lib/month";

export async function chooseOption(user: UserEvent, trigger: HTMLElement, name: string | RegExp) {
  await user.click(trigger);
  await user.click(await screen.findByRole("option", { name }));
}

export async function chooseMonth(user: UserEvent, trigger: HTMLElement, month: string) {
  await user.click(trigger);
  const dialog = await screen.findByRole("dialog", { name: /pilih/i });
  const year = Number(month.slice(0, 4));
  for (let guard = 0; guard < 60; guard++) {
    const shown = Number(within(dialog).getByText(/^\d{4}$/).textContent);
    if (shown === year) break;
    await user.click(within(dialog).getByRole("button", { name: shown < year ? "Tahun berikutnya" : "Tahun sebelumnya" }));
  }
  await user.click(within(dialog).getByRole("button", { name: formatMonth(month) }));
}

export async function chooseDate(user: UserEvent, trigger: HTMLElement, date: string) {
  await user.click(trigger);
  const dialog = await screen.findByRole("dialog", { name: /pilih/i });
  const target = date.slice(0, 7);
  for (let guard = 0; guard < 60; guard++) {
    const label = within(dialog).getByRole("grid").getAttribute("aria-label") ?? "";
    const [name, y] = label.split(" ");
    const shown = `${y}-${String(MONTH_NAMES_ID.indexOf(name as (typeof MONTH_NAMES_ID)[number]) + 1).padStart(2, "0")}`;
    if (shown === target) break;
    await user.click(within(dialog).getByRole("button", { name: shown < target ? "Bulan berikutnya" : "Bulan sebelumnya" }));
  }
  const day = Number(date.slice(8, 10));
  await user.click(within(dialog).getByRole("button", { name: `${day} ${formatMonth(target)}` }));
}

