import { cn } from "@/lib/utils";

export type Column<T> = {
  id: string;
  header: string;
  cell: (row: T) => React.ReactNode;
  align?: "left" | "right";
  desktopOnly?: boolean;
};

type Props<T> = {
  caption: string;
  rows: T[];
  rowKey: (row: T) => string;
  columns: Column<T>[];
  /** First column is the row title on desktop; on phones the title and aside head each card. */
  mobileTitle: (row: T) => React.ReactNode;
  mobileAside?: (row: T) => React.ReactNode;
  rowClass?: (row: T) => string | undefined;
};

export function DataTable<T>({ caption, rows, rowKey, columns, mobileTitle, mobileAside, rowClass }: Props<T>) {
  const rest = columns.slice(1);
  const mobileCols = rest.filter((c) => !c.desktopOnly);
  return (
    <>
      <div className="hidden overflow-x-auto md:block">
        <table className="w-full min-w-max border-separate border-spacing-0 text-sm">
          <caption className="sr-only">{caption}</caption>
          <thead>
            <tr>
              {columns.map((c, i) => (
                <th
                  key={c.id}
                  scope="col"
                  className={cn(
                    "border-b border-border bg-surface px-3 py-2.5 text-xs font-medium text-muted",
                    c.align === "right" ? "text-right" : "text-left",
                    i === 0 && "sticky left-0 z-10",
                  )}
                >
                  {c.header}
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {rows.map((row) => (
              <tr key={rowKey(row)} className={cn("bg-surface", rowClass?.(row))}>
                {columns.map((c, i) =>
                  i === 0 ? (
                    <th key={c.id} scope="row" className="sticky left-0 z-10 whitespace-nowrap border-b border-border bg-inherit px-3 py-3 text-left font-medium">
                      {c.cell(row)}
                    </th>
                  ) : (
                    <td key={c.id} className={cn("whitespace-nowrap border-b border-border px-3 py-3 tabular-nums", c.align === "right" && "text-right")}>
                      {c.cell(row)}
                    </td>
                  ),
                )}
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      <ul aria-label={caption} className="divide-y divide-border md:hidden">
        {rows.map((row) => (
          <li key={rowKey(row)} className={cn("space-y-3 py-4", rowClass?.(row))}>
            <div className="flex items-center justify-between gap-3">
              <p className="min-w-0 font-semibold">{mobileTitle(row)}</p>
              {mobileAside?.(row)}
            </div>
            <dl className="grid grid-cols-2 gap-x-4 gap-y-2.5 text-sm">
              {mobileCols.map((c) => (
                <div key={c.id} className="min-w-0">
                  <dt className="text-xs text-muted">{c.header}</dt>
                  <dd className="tabular-nums">{c.cell(row)}</dd>
                </div>
              ))}
            </dl>
          </li>
        ))}
      </ul>
    </>
  );
}
