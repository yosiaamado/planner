"use client";

import { Calculator, Plus, Trash2 } from "lucide-react";
import { useRef, useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Card } from "@/components/ui/card";
import { PageHeader } from "@/components/ui/page-header";
import { describeError } from "@/lib/api/errors";
import { usePlatforms } from "@/lib/api/platforms";
import { useSettings } from "@/lib/api/settings";
import { MAX_SCENARIOS, useLoanOptions, useRunSimulation, useSaveScenario, type SavedScenario, type ScenarioInput, type ScenarioResult } from "@/lib/api/simulation";
import type { Month } from "@/lib/api/types";
import { addMonths } from "@/lib/month";
import { useCurrentMonth } from "@/lib/use-current-month";
import { cn } from "@/lib/utils";
import { ApplySheet } from "./apply-sheet";
import { LoanAdviceCard, type AdvisedLoan, type AdviceAdjustments } from "./loan-advice-card";
import { OfferComparison } from "./offer-comparison";
import { SavedScenarios } from "./saved-scenarios";
import { draftOffer, draftToInput, findThr, inputToDraft, isUntouched, newDraft, uid, type Draft } from "./scenario-draft";
import { SimulationGuide } from "./simulation-guide";
import { ScenarioForm } from "./scenario-form";
import { ScenarioResults } from "./scenario-results";

const MONTH_SPAN = 36;

type Ran = { results: ScenarioResult[]; inputs: ScenarioInput[]; names: string[]; signature: string };

export function SimulationView() {
  const { month } = useCurrentMonth();
  // Drafts are built from the running month, so start over when settings reveal a different one.
  return <SimulationBody key={month} currentMonth={month} />;
}

function SimulationBody({ currentMonth }: { currentMonth: Month }) {
  const [drafts, setDrafts] = useState<Draft[]>(() => [newDraft(0, currentMonth)]);
  const [activeId, setActiveId] = useState(drafts[0].id);
  const [ran, setRan] = useState<Ran | null>(null);
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [shown, setShown] = useState(0);
  const [applyIndex, setApplyIndex] = useState<number | null>(null);

  const form = useRef<HTMLDivElement>(null);

  const settings = useSettings();
  const platformsQ = usePlatforms(false);
  const loansQ = useLoanOptions();
  const run = useRunSimulation();
  const save = useSaveScenario();

  const platforms = platformsQ.data ?? [];
  const thrId = findThr(platforms)?.id;
  const months = Array.from({ length: MONTH_SPAN }, (_, i) => addMonths(currentMonth, i));
  const active = drafts.find((d) => d.id === activeId) ?? drafts[0];
  const atLimit = drafts.length >= MAX_SCENARIOS;

  const signature = JSON.stringify(drafts.map((d) => draftToInput(d, { thrPlatformId: thrId })));
  const offers = drafts.flatMap((d) => draftOffer(d) ?? []);
  const stale = ran !== null && ran.signature !== signature;

  function patch(id: string, p: Partial<Draft>) {
    setDrafts((list) => list.map((d) => (d.id === id ? { ...d, ...p } : d)));
    setErrors((e) => (id in e ? Object.fromEntries(Object.entries(e).filter(([k]) => k !== id)) : e));
  }

  function add(d?: Draft) {
    if (atLimit) return;
    const next = d ?? newDraft(drafts.length, currentMonth);
    setDrafts((list) => [...list, next]);
    setActiveId(next.id);
  }

  function remove(id: string) {
    if (drafts.length <= 1) return;
    const rest = drafts.filter((d) => d.id !== id);
    setDrafts(rest);
    if (activeId === id) setActiveId(rest[0].id);
    setRan(null);
  }

  function submit() {
    const built = drafts.map((d) => ({ d, r: draftToInput(d, { thrPlatformId: thrId }) }));
    const bad = built.filter((b) => !b.r.ok);
    if (bad.length > 0) {
      setErrors(Object.fromEntries(bad.map((b) => [b.d.id, b.r.ok ? "" : b.r.error])));
      setActiveId(bad[0].d.id);
      return;
    }
    setErrors({});
    const inputs = built.map((b) => (b.r.ok ? b.r.input : (undefined as never)));
    run.mutate(inputs, {
      onSuccess: ({ results }) => {
        setRan({ results, inputs, names: drafts.map((d) => d.nama.trim()), signature });
        setShown(Math.max(0, drafts.findIndex((d) => d.id === active.id)));
      },
    });
  }

  function saveScenario(i: number) {
    if (!ran) return;
    save.mutate(
      { nama: ran.names[i], input: ran.inputs[i] },
      { onSuccess: () => toast.success(`${ran.names[i]} tersimpan`), onError: (e) => toast.error(describeError(e)) },
    );
  }

  function loadSaved(s: SavedScenario) {
    const loaded = inputToDraft(s.input, s.nama, drafts.length, currentMonth, thrId);
    open(loaded, `${s.nama} dimuat. Tekan Hitung simulasi untuk melihat hasilnya.`);
  }

  function takeAdvice(loan: AdvisedLoan, adjustments: AdviceAdjustments) {
    const extraExpense = adjustments.extraExpense.map((line) => ({ id: uid(), ...line }));
    const overrides = adjustments.overrides.map((o) => ({ id: uid(), ...o }));
    open({ ...newDraft(drafts.length, currentMonth), nama: "Saran pinjaman", kind: "institusi", ...loan, extraExpense, overrides }, "Saran dibuka sebagai skenario. Tekan Hitung simulasi untuk rinciannya.");
  }

  function open(loaded: Draft, message: string) {
    // A page that was just opened holds one blank scenario; take its place instead of sitting next to it.
    if (drafts.length === 1 && isUntouched(drafts[0], currentMonth)) {
      setDrafts([loaded]);
      setActiveId(loaded.id);
    } else {
      add(loaded);
    }
    toast.success(message);
    form.current?.scrollIntoView?.({ block: "start" });
  }

  const buffer = settings.data?.bufferMinimum;
  const activeError = errors[active.id];

  return (
    <div className="space-y-3 lg:space-y-4">
      <PageHeader
        eyebrow="Tidak mengubah data asli"
        title="Simulasi"
        description={`Coba satu pinjaman, atau bandingkan sampai ${MAX_SCENARIOS}, dan lihat dampaknya pada saldo tiap bulan.`}
      />

      <SimulationGuide buffer={buffer} />

      <SavedScenarios canLoad={!atLimit} onLoad={loadSaved} />

      <div ref={form} className="scroll-mt-24">
      <Card aria-label="Skenario" index={0}>
        <div className="flex flex-wrap items-center gap-2">
          <div role="tablist" aria-label="Skenario" className="flex min-w-0 flex-1 flex-wrap gap-1 rounded-3xl border border-border bg-surface-2 p-1 sm:w-fit sm:flex-none">
            {drafts.map((d) => (
              <button
                key={d.id}
                type="button"
                role="tab"
                id={`tab-${d.id}`}
                aria-selected={d.id === active.id}
                aria-controls={`panel-${d.id}`}
                onClick={() => setActiveId(d.id)}
                className={cn(
                  "min-h-11 max-w-44 truncate rounded-full px-4 text-sm font-semibold transition-colors duration-150 active:scale-95",
                  d.id === active.id ? "bg-accent text-accent-fg" : "text-muted hover:text-text",
                  errors[d.id] && "ring-2 ring-danger",
                )}
              >
                {d.nama.trim() || "Tanpa nama"}
              </button>
            ))}
          </div>
          <Button variant="secondary" onClick={() => add()} disabled={atLimit}>
            <Plus className="size-4" aria-hidden />
            Tambah skenario
          </Button>
        </div>
        {atLimit ? <p className="mt-2 text-xs text-muted">Maksimal {MAX_SCENARIOS} skenario. Hapus satu untuk menambah yang baru.</p> : null}

        <div role="tabpanel" id={`panel-${active.id}`} aria-labelledby={`tab-${active.id}`} className="mt-5 border-t border-border pt-5">
          <ScenarioForm
            draft={active}
            onChange={(p) => patch(active.id, p)}
            loans={loansQ.data ?? []}
            platforms={platforms}
            months={months}
            currentMonth={currentMonth}
            bufferMinimum={buffer ?? 0}
            build={(opts) => draftToInput(active, { thrPlatformId: thrId, ...opts })}
          />
          {drafts.length > 1 ? (
            <Button variant="ghost" className="mt-4 text-danger" onClick={() => remove(active.id)}>
              <Trash2 className="size-4" aria-hidden />
              Hapus {active.nama.trim() || "skenario ini"}
            </Button>
          ) : null}
        </div>

        {activeError ? (
          <p role="alert" className="mt-4 rounded-xl bg-danger-soft px-4 py-3 text-sm font-medium text-danger">
            {activeError}
          </p>
        ) : null}
        {Object.keys(errors).length > 1 ? <p className="mt-2 text-xs text-danger">Skenario bertanda merah masih perlu dilengkapi.</p> : null}

        <div className="mt-5 flex flex-col gap-3 sm:flex-row sm:items-center">
          <Button onClick={submit} disabled={run.isPending || !settings.data} className="sm:min-w-56">
            <Calculator className="size-4" aria-hidden />
            {run.isPending ? "Menghitung…" : `Hitung ${drafts.length > 1 ? `${drafts.length} skenario` : "simulasi"}`}
          </Button>
          {!settings.data && !settings.isError ? <span className="text-xs text-muted">Memuat pengaturan…</span> : null}
          {settings.isError ? <span className="text-xs text-danger">Pengaturan belum termuat, buffer tidak diketahui. Muat ulang halaman.</span> : null}
        </div>
        {run.isError ? (
          <p role="alert" className="mt-3 text-sm font-medium text-danger">
            Simulasi gagal. {describeError(run.error)}
          </p>
        ) : null}
        {offers.length > 1 ? <OfferComparison offers={offers} /> : null}
      </Card>
      </div>

      {ran && buffer !== undefined ? (
        <div className={cn("space-y-3 transition-opacity duration-150 lg:space-y-4", run.isPending && "opacity-60")}>
          {stale ? (
            <p role="status" className="rounded-xl bg-warning-soft px-4 py-3 text-sm font-medium text-warning">
              Isian berubah sejak hitungan terakhir. Tekan Hitung untuk memperbarui hasil.
            </p>
          ) : null}
          <ScenarioResults
            results={ran.results}
            names={ran.names}
            shown={shown}
            onShow={setShown}
            buffer={buffer}
            stale={stale}
            canApply={ran.inputs.map((i) => i.loans.length > 0)}
            onSave={saveScenario}
            onApply={setApplyIndex}
            saving={save.isPending}
          />
        </div>
      ) : null}

      <LoanAdviceCard currentMonth={currentMonth} months={months} settingsBuffer={buffer} example={active} canUse={!atLimit} onUse={takeAdvice} />

      {ran && applyIndex !== null && ran.inputs[applyIndex] ? (
        <ApplySheet
          open
          onOpenChange={(o) => !o && setApplyIndex(null)}
          name={ran.names[applyIndex]}
          input={ran.inputs[applyIndex]}
          loan={ran.results[applyIndex]?.loans[0]}
          platforms={platforms}
        />
      ) : null}
    </div>
  );
}
