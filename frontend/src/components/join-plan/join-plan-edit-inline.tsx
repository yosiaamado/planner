"use client";

import { useState } from "react";
import { toast } from "sonner";
import { JoinPlanForm, splitError, type JoinPlanFieldErrors } from "./join-plan-form";
import { useUpdateJoinPlan, type JoinPlanDetail } from "@/lib/api/join-plans";

export function JoinPlanEditInline({ plan, onDone, onCancel }: { plan: JoinPlanDetail; onDone: () => void; onCancel: () => void }) {
  const update = useUpdateJoinPlan(plan.id);
  const [fields, setFields] = useState<JoinPlanFieldErrors>({});
  const [formError, setFormError] = useState<string | null>(null);

  return (
    <JoinPlanForm
      ariaLabel="Ubah Join Plan"
      title="Ubah Join Plan"
      initial={plan}
      needsName={false}
      pending={update.isPending}
      submitLabel="Simpan"
      formError={formError}
      serverErrors={fields}
      onCancel={onCancel}
      onSubmit={(v) => {
        setFields({});
        setFormError(null);
        update.mutate(v, {
          onSuccess: () => {
            toast.success("Join Plan diperbarui");
            onDone();
          },
          onError: (err) => {
            const r = splitError(err);
            setFields(r.fields);
            setFormError(r.formError);
          },
        });
      }}
    />
  );
}
