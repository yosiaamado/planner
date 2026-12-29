import { useCallback, useEffect, useRef, useState } from "react";
import { cn } from "@/lib/utils";

// Tells the user which side still has hidden columns; sticky first column gets a shadow once content slides under it.
function useScrollEdges() {
  const ref = useRef<HTMLDivElement>(null);
  const [edges, setEdges] = useState({ left: false, right: false });
  const update = useCallback(() => {
    const el = ref.current;
    if (!el) return;
    const left = el.scrollLeft > 1;
    const right = el.scrollLeft + el.clientWidth < el.scrollWidth - 1;
    setEdges((e) =>
      e.left === left && e.right === right ? e : { left, right },
    );
  }, []);
  useEffect(() => {
    const el = ref.current;
    if (!el || typeof ResizeObserver === "undefined") return;
    update();
    const ro = new ResizeObserver(update);
    ro.observe(el);
    if (el.firstElementChild) ro.observe(el.firstElementChild);
    return () => ro.disconnect();
  }, [update]);
  return { ref, edges, update };
}

export type Column<T> = {
  id: string;
  header: string;
  cell: (row: T) => React.ReactNode;
  align?: "left" | "right";
  desktopOnly?: boolean;
  /** Phones: shown as the large figure of the month card instead of in the grid. */
  highlight?: boolean;
  /** Phones: tucked behind a "Rincian lainnya" disclosure so a month card stays short. */
  secondary?: boolean;
  /** Marks single cells, e.g. a background for a balance below zero. */
  cellClass?: (row: T) => string | undefined;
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

export function DataTable<T>({
  caption,
  rows,
  rowKey,
  columns,
  mobileTitle,
  mobileAside,
  rowClass,
}: Props<T>) {
  const rest = columns.slice(1).filter((c) => !c.desktopOnly);
  const hero = rest.find((c) => c.highlight);
  const primary = rest.filter((c) => !c.highlight && !c.secondary);
  const secondary = rest.filter((c) => !c.highlight && c.secondary);

  const { ref, edges, update } = useScrollEdges();

  return (
    <>
      <div className="relative hidden md:block">
        <div
          ref={ref}
          onScroll={update}
          tabIndex={0}
          role="region"
          aria-label={`${caption}, geser untuk melihat kolom lain`}
          className="overflow-x-auto rounded-xl focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
        >
          <table className="w-full min-w-max border-separate border-spacing-0 text-sm">
            <caption className="sr-only">{caption}</caption>
            <thead>
              <tr>
                {columns.map((c, i) => (
                  <th
                    key={c.id}
                    scope="col"
                    className={cn(
                      "border-b border-border-strong bg-surface px-3 py-3 text-xs font-medium text-muted",
                      c.align === "right" ? "text-right" : "text-left",
                      i === 0 &&
                        cn(
                          "sticky left-0 z-10",
                          edges.left &&
                            "shadow-[8px_0_12px_-8px_rgb(0_0_0/0.25)]",
                        ),
                    )}
                  >
                    {c.header}
                  </th>
                ))}
              </tr>
            </thead>
            <tbody>
              {rows.map((row) => (
                <tr
                  key={rowKey(row)}
                  className={cn("bg-surface", rowClass?.(row))}
                >
                  {columns.map((c, i) =>
                    i === 0 ? (
                      <th
                        key={c.id}
                        scope="row"
                        className={cn(
                          "sticky left-0 z-10 whitespace-nowrap border-b border-border bg-inherit px-3 py-3.5 text-left font-medium",
                          edges.left &&
                            "shadow-[8px_0_12px_-8px_rgb(0_0_0/0.25)]",
                        )}
                      >
                        {c.cell(row)}
                      </th>
                    ) : (
                      <td
                        key={c.id}
                        className={cn(
                          "whitespace-nowrap border-b border-border px-3 py-3.5 tabular-nums",
                          c.align === "right" && "text-right",
                          c.cellClass?.(row),
                        )}
                      >
                        {c.cell(row)}
                      </td>
                    ),
                  )}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        {edges.right ? (
          <div
            aria-hidden
            className="pointer-events-none absolute inset-y-0 right-0 w-16 bg-gradient-to-l from-surface to-transparent"
          />
        ) : null}
      </div>

      <ul aria-label={caption} className="space-y-2 md:hidden">
        {rows.map((row) => (
          <li
            key={rowKey(row)}
            className={cn("rounded-2xl bg-surface-2 p-4", rowClass?.(row))}
          >
            <div className="flex items-center justify-between gap-3">
              <p className="min-w-0 font-semibold">{mobileTitle(row)}</p>
              {mobileAside?.(row)}
            </div>
            {hero ? (
              <div className={cn("mt-3", hero.cellClass?.(row) && ["-mx-2 rounded-xl px-2 py-1.5", hero.cellClass(row)])}>
                <p className="text-xs text-muted">{hero.header}</p>
                <p className="mt-0.5 text-2xl font-light tracking-tight tabular-nums">
                  {hero.cell(row)}
                </p>
              </div>
            ) : null}
            <dl className="mt-3 grid grid-cols-2 gap-x-4 gap-y-3 text-sm">
              {primary.map((c) => (
                <div key={c.id} className="min-w-0">
                  <dt className="text-xs text-muted">{c.header}</dt>
                  <dd className="tabular-nums">{c.cell(row)}</dd>
                </div>
              ))}
            </dl>
            {secondary.length > 0 ? (
              <details className="group mt-3 border-t border-border pt-1">
                <summary className="flex min-h-11 cursor-pointer list-none items-center justify-between text-xs font-medium text-muted [&::-webkit-details-marker]:hidden">
                  Rincian lainnya
                  <span
                    aria-hidden
                    className="transition-transform duration-150 group-open:rotate-180"
                  >
                    ▾
                  </span>
                </summary>
                <dl className="grid grid-cols-2 gap-x-4 gap-y-3 pb-1 pt-2 text-sm">
                  {secondary.map((c) => (
                    <div key={c.id} className="min-w-0">
                      <dt className="text-xs text-muted">{c.header}</dt>
                      <dd className="tabular-nums">{c.cell(row)}</dd>
                    </div>
                  ))}
                </dl>
              </details>
            ) : null}
          </li>
        ))}
      </ul>
    </>
  );
}
