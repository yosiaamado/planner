import { AlertTriangle, Inbox, SearchX } from "lucide-react";
import { Card } from "@/components/ui/card";
import { cn } from "@/lib/utils";

const ICONS = { error: AlertTriangle, empty: Inbox, "no-results": SearchX };

export function StatePanel({
  kind,
  title,
  description,
  children,
  className,
}: {
  kind: "error" | "empty" | "no-results";
  title: string;
  description?: string;
  children?: React.ReactNode;
  className?: string;
}) {
  const Icon = ICONS[kind];
  return (
    <Card
      as="div"
      role={kind === "error" ? "alert" : undefined}
      className={cn("flex flex-col items-center gap-1 p-8 text-center", kind !== "error" && "border-dashed", className)}
    >
      <span
        aria-hidden
        className={cn("mb-2 flex size-12 items-center justify-center rounded-full", kind === "error" ? "bg-danger-soft text-danger" : "bg-accent-soft text-accent-text")}
      >
        <Icon className="size-5" />
      </span>
      <p className="font-semibold">{title}</p>
      {description ? <p className="mx-auto max-w-sm text-sm text-muted">{description}</p> : null}
      {children ? <div className="mt-3">{children}</div> : null}
    </Card>
  );
}
