"use client";

import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { Toaster } from "sonner";
import { ApiError } from "@/lib/api/errors";
import { RegisterSw } from "@/components/pwa/register-sw";

const MOCKS = process.env.NODE_ENV !== "production" && process.env.NEXT_PUBLIC_API_MOCKS === "1";

let mockStart: Promise<unknown> | null = null;

function makeClient() {
  return new QueryClient({
    defaultOptions: {
      queries: {
        staleTime: 30_000,
        refetchOnWindowFocus: false,
        retry: (count, err) => !(err instanceof ApiError && err.status < 500) && count < 2,
      },
    },
  });
}

export function Providers({ children }: { children: React.ReactNode }) {
  const [client] = useState(makeClient);
  const [ready, setReady] = useState(!MOCKS);

  useEffect(() => {
    if (!MOCKS) return;
    // Strict Mode runs this effect twice; MSW refuses a second start().
    mockStart ??= import("@/mocks/browser").then((m) => m.worker.start({ onUnhandledFrame: "bypass" }));
    void mockStart.then(() => setReady(true));
  }, []);

  return (
    <QueryClientProvider client={client}>
      {ready ? children : null}
      <Toaster position="top-center" richColors closeButton />
      <RegisterSw />
    </QueryClientProvider>
  );
}
