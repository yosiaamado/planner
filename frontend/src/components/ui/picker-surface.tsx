"use client";

import * as Dialog from "@radix-ui/react-dialog";
import * as Popover from "@radix-ui/react-popover";
import { ChevronDown, X } from "lucide-react";
import { useId, useRef, useState } from "react";
import { cn } from "@/lib/utils";
import { useMediaQuery } from "@/lib/use-media-query";
import { inputClass } from "./field";

export type PickerFieldProps = {
  id?: string;
  "aria-describedby"?: string;
  "aria-invalid"?: boolean;
  "aria-label"?: string;
  disabled?: boolean;
  className?: string;
  placeholder?: string;
};

const triggerClass = cn(inputClass, "inline-flex items-center justify-between gap-2 text-left disabled:cursor-not-allowed disabled:opacity-60");

function TriggerContent({ display, placeholder }: { display: React.ReactNode | null; placeholder?: string }) {
  return (
    <>
      <span className={cn("min-w-0 flex-1 truncate", display == null && "text-muted")}>{display ?? placeholder ?? "Pilih"}</span>
      <ChevronDown className="size-4 shrink-0 text-muted" aria-hidden />
    </>
  );
}

// Popover from 640px up, bottom sheet below. Content is unmounted while closed, so children reset their local state on every open.
export function PickerSurface({
  title,
  display,
  fieldProps,
  children,
  contentClassName,
  escapeGuard,
}: {
  title: string;
  display: React.ReactNode | null;
  fieldProps: PickerFieldProps;
  children: (api: { close: () => void }) => React.ReactNode;
  contentClassName?: string;
  // Returns true when Escape was consumed by an inner view, so the picker stays open.
  escapeGuard?: React.RefObject<(() => boolean) | null>;
}) {
  const wide = useMediaQuery("(min-width: 640px)");
  const [open, setOpen] = useState(false);
  const triggerRef = useRef<HTMLButtonElement>(null);
  const contentRef = useRef<HTMLDivElement>(null);
  const contentId = useId();
  const { placeholder, className, ...aria } = fieldProps;

  function onOpenAutoFocus(e: Event) {
    const el = contentRef.current?.querySelector<HTMLElement>("[data-autofocus]");
    if (el) {
      e.preventDefault();
      el.focus();
    }
  }
  function onCloseAutoFocus(e: Event) {
    e.preventDefault();
    triggerRef.current?.focus();
  }
  function onEscapeKeyDown(e: KeyboardEvent) {
    if (escapeGuard?.current?.()) e.preventDefault();
  }
  const body = open ? children({ close: () => setOpen(false) }) : null;
  const triggerProps = {
    ref: triggerRef,
    type: "button" as const,
    className: cn(triggerClass, className),
    ...aria,
    "aria-haspopup": "dialog" as const,
    "aria-expanded": open,
    "aria-controls": open ? contentId : undefined,
  };

  if (wide) {
    return (
      <Popover.Root open={open} onOpenChange={setOpen}>
        <Popover.Trigger asChild>
          <button {...triggerProps}>
            <TriggerContent display={display} placeholder={placeholder} />
          </button>
        </Popover.Trigger>
        <Popover.Portal>
          <Popover.Content
            ref={contentRef}
            id={contentId}
            aria-label={title}
            align="start"
            sideOffset={6}
            collisionPadding={8}
            onOpenAutoFocus={onOpenAutoFocus}
            onCloseAutoFocus={onCloseAutoFocus}
            onEscapeKeyDown={onEscapeKeyDown}
            className={cn("anim-overlay z-50 w-[min(20rem,calc(100vw-1rem))] rounded-2xl border border-border-strong bg-surface p-3 text-text shadow-xl", contentClassName)}
          >
            {body}
          </Popover.Content>
        </Popover.Portal>
      </Popover.Root>
    );
  }

  return (
    <Dialog.Root open={open} onOpenChange={setOpen}>
      <button {...triggerProps} onClick={() => setOpen(true)}>
        <TriggerContent display={display} placeholder={placeholder} />
      </button>
      <Dialog.Portal>
        <Dialog.Overlay className="anim-overlay fixed inset-0 z-50 bg-(--overlay) backdrop-blur-sm" />
        <Dialog.Content
          ref={contentRef}
          id={contentId}
          aria-describedby={undefined}
          onOpenAutoFocus={onOpenAutoFocus}
          onCloseAutoFocus={onCloseAutoFocus}
          onEscapeKeyDown={onEscapeKeyDown}
          className={cn(
            "anim-sheet fixed inset-x-0 bottom-0 z-50 max-h-[92dvh] overflow-y-auto rounded-t-3xl border border-border-strong bg-surface p-5 pb-[max(1.25rem,env(safe-area-inset-bottom))] text-text shadow-2xl",
            contentClassName,
          )}
        >
          <div className="mb-3 flex items-center justify-between gap-4">
            <Dialog.Title className="text-lg font-semibold tracking-tight">{title}</Dialog.Title>
            <Dialog.Close aria-label="Tutup" className="-mr-2 inline-flex size-11 items-center justify-center rounded-full text-muted transition-colors hover:bg-surface-2 hover:text-text">
              <X className="size-5" aria-hidden />
            </Dialog.Close>
          </div>
          {body}
        </Dialog.Content>
      </Dialog.Portal>
    </Dialog.Root>
  );
}
