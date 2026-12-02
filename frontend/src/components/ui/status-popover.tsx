"use client";

import * as Popover from "@radix-ui/react-popover";
import { useId, useRef, useState } from "react";
import { useMediaQuery } from "@/lib/use-media-query";

export type StatusPopoverApi = { touch: boolean; open: () => void; describedBy?: string };

// Tooltip on hover and keyboard focus where a pointer can hover; on touch the same content opens as a tap-to-open popover with actions.
export function StatusPopover({
  content,
  actions,
  children,
}: {
  content: React.ReactNode;
  actions?: (close: () => void) => React.ReactNode;
  children: (api: StatusPopoverApi) => React.ReactNode;
}) {
  const touch = useMediaQuery("(hover: none)");
  const [open, setOpen] = useState(false);
  const timer = useRef<ReturnType<typeof setTimeout>>(undefined);
  const id = useId();

  function show(delay: number) {
    clearTimeout(timer.current);
    timer.current = setTimeout(() => setOpen(true), delay);
  }
  function hide() {
    clearTimeout(timer.current);
    setOpen(false);
  }

  const hoverProps = touch
    ? {}
    : {
        onPointerEnter: (e: React.PointerEvent) => e.pointerType === "mouse" && show(250),
        onPointerLeave: hide,
        onFocus: () => show(0),
        onBlur: hide,
      };

  return (
    <Popover.Root open={open} onOpenChange={(o) => (o ? setOpen(true) : hide())}>
      <Popover.Anchor asChild>
        <div {...hoverProps} className="flex items-center justify-end">
          {children({ touch, open: () => setOpen(true), describedBy: open && !touch ? id : undefined })}
        </div>
      </Popover.Anchor>
      <Popover.Portal>
        <Popover.Content
          id={id}
          role={touch ? "dialog" : "tooltip"}
          aria-label={touch ? "Detail status" : undefined}
          side="top"
          align="end"
          sideOffset={6}
          collisionPadding={8}
          onOpenAutoFocus={(e) => {
            if (!touch) e.preventDefault();
          }}
          onCloseAutoFocus={(e) => e.preventDefault()}
          className={`anim-overlay z-50 w-max max-w-64 rounded-xl border border-border-strong bg-surface p-3 text-sm text-text shadow-xl ${touch ? "" : "pointer-events-none"}`}
        >
          {content}
          {touch && actions ? <div className="mt-3 flex gap-2">{actions(() => setOpen(false))}</div> : null}
        </Popover.Content>
      </Popover.Portal>
    </Popover.Root>
  );
}
