"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";
import { toast } from "sonner";
import { useMe } from "@/lib/api/auth";
import { useCreateJoinPlan } from "@/lib/api/join-plans";
import { JoinPlanForm, splitError, type JoinPlanFieldErrors } from "./join-plan-form";

export function JoinPlanCreateInline({ onCancel }: { onCancel: () => void }) {
  const router = useRouter();
  const me = useMe();
  const create = useCreateJoinPlan();
  const [fields, setFields] = useState<JoinPlanFieldErrors>({});
  const [formError, setFormError] = useState<string | null>(null);
  const needsName = me.data ? me.data.user.name.trim() === "" : false;

  return (
    <JoinPlanForm
      ariaLabel="Buat Join Plan"
      title="Buat Join Plan"
      needsName={needsName || !!fields.namaTampilan}
      pending={create.isPending}
      submitLabel="Buat"
      formError={formError}
      serverErrors={fields}
      onCancel={onCancel}
      onSubmit={(v) => {
        setFields({});
        setFormError(null);
        create.mutate(v, {
          onSuccess: (plan) => {
            toast.success("Join Plan dibuat");
            router.push(`/join-plan/${plan.id}`);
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
