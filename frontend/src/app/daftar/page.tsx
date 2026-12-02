import type { Metadata } from "next";
import { Suspense } from "react";
import { AmbientGlow } from "@/components/page/ambient-glow";
import { PageHeader } from "@/components/ui/page-header";
import { ThemeToggle } from "@/components/ui/theme-toggle";
import { RegisterForm } from "./register-form";

export const metadata: Metadata = { title: "Daftar" };

export default function RegisterPage() {
  return (
    <main className="relative isolate flex min-h-dvh items-center justify-center overflow-hidden px-4 py-10">
      <AmbientGlow />
      <div className="absolute right-4 top-4">
        <ThemeToggle />
      </div>
      <div className="anim-rise w-full max-w-sm">
        <div className="mb-8 flex flex-col items-center gap-4 text-center">
          <span className="flex size-14 items-center justify-center rounded-full bg-accent text-accent-fg shadow-[0_10px_40px_-8px_var(--accent)]" aria-hidden>
            <svg viewBox="0 0 24 24" className="size-6" fill="currentColor"><rect x="4" y="13" width="4" height="7" rx="1" /><rect x="10" y="9" width="4" height="11" rx="1" /><rect x="16" y="4" width="4" height="16" rx="1" /></svg>
          </span>
          <PageHeader
            className="justify-center text-center"
            title="Buat akun Debt Planner"
            description="Daftar gratis dan mulai catat utang, cicilan, dan arus kas Anda."
          />
        </div>
        <Suspense fallback={null}>
          <RegisterForm />
        </Suspense>
      </div>
    </main>
  );
}
