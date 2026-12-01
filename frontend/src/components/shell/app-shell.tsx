import { ModeRedirect } from "./app-switcher";
import { BottomNav } from "./bottom-nav";
import { CatatFab } from "./catat-fab";
import { OfflineBanner } from "./offline-banner";
import { TopBar } from "./top-bar";

export function AppShell({ children }: { children: React.ReactNode }) {
  return (
    <div className="min-h-dvh">
      <a
        href="#konten"
        className="sr-only focus:not-sr-only focus:fixed focus:left-4 focus:top-4 focus:z-50 focus:rounded-xl focus:bg-surface focus:px-4 focus:py-2"
      >
        Lewati ke konten
      </a>
      <ModeRedirect />
      <TopBar />
      <OfflineBanner />
      <main id="konten" className="mx-auto max-w-[1280px] px-3 pb-[calc(11rem+env(safe-area-inset-bottom))] pt-4 lg:px-6 lg:pb-16 lg:pt-6">
        {children}
      </main>
      <BottomNav />
      <CatatFab />
    </div>
  );
}
