import { Skeleton } from "@/components/ui/skeleton";

export function DashboardSkeleton() {
  return (
    <div aria-busy="true" aria-label="Memuat dashboard" className="space-y-4">
      <Skeleton className="h-9 w-48" />
      <div className="grid gap-3 lg:grid-cols-12 lg:gap-4">
        <Skeleton className="h-48 rounded-3xl lg:col-span-4" />
        <Skeleton className="h-48 rounded-3xl lg:col-span-4" />
        <Skeleton className="h-48 rounded-3xl lg:col-span-4" />
        <Skeleton className="h-96 rounded-3xl lg:col-span-8 lg:row-span-2 lg:h-auto" />
        <Skeleton className="h-60 rounded-3xl lg:col-span-4 lg:row-span-2 lg:h-auto" />
        <Skeleton className="h-60 rounded-3xl lg:col-span-6" />
        <Skeleton className="h-60 rounded-3xl lg:col-span-6" />
        <Skeleton className="h-96 rounded-3xl lg:col-span-7" />
        <Skeleton className="h-96 rounded-3xl lg:col-span-5" />
        <Skeleton className="h-80 rounded-3xl lg:col-span-7 lg:row-span-2 lg:h-auto" />
        <Skeleton className="h-60 rounded-3xl lg:col-span-5" />
        <Skeleton className="h-48 rounded-3xl lg:col-span-5" />
      </div>
    </div>
  );
}
