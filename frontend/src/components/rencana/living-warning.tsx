import { AlertTriangle } from "lucide-react";
import { StatusPopover } from "@/components/ui/status-popover";
import type { LivingPeringatan } from "@/lib/api/living-cost";
import { warningText } from "@/lib/living-warning";

export function MonthWarning({ warning }: { warning: LivingPeringatan }) {
  const text = warningText(warning);
  return (
    <StatusPopover content={<p>{text}</p>}>
      {({ touch, open }) => (
        <button
          type="button"
          aria-label={text}
          onClick={touch ? open : undefined}
          className="mb-1 inline-flex size-8 items-center justify-center rounded-full bg-warning-soft text-warning focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
        >
          <AlertTriangle className="size-4" aria-hidden />
        </button>
      )}
    </StatusPopover>
  );
}
