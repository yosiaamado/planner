import { BottomNav } from "./bottom-nav";
import { CatatFab } from "./catat-fab";
import { OfflineBanner } from "./offline-banner";
import { Sidebar } from "./sidebar";

export function AppShell({ children }: { children: React.ReactNode }) {
  return (
    <div className="min-h-dvh lg:pl-64">
      <a
        href="#konten"
        className="sr-only focus:not-sr-only focus:fixed focus:left-4 focus:top-4 focus:z-50 focus:rounded-lg focus:bg-surface focus:px-4 focus:py-2"
      >
        Lewati ke konten
      </a>
      <Sidebar />
      <OfflineBanner />
      <main id="konten" className="mx-auto max-w-5xl px-4 pb-40 pt-6 lg:px-8 lg:pb-16 lg:pt-10">
        {children}
      </main>
      <BottomNav />
      <CatatFab />
    </div>
  );
}
