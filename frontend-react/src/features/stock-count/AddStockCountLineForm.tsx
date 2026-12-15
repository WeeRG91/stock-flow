import { useId, useRef } from "react";
import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { ApiError } from "@/lib/ApiError";
import type {
  AddStockCountLineResult,
  GetStockCountInventorySnapshotResult,
} from "@/types/api";
import {
  addStockCountLineSchema,
  type AddStockCountLineFormValues,
} from "./addStockCountLineSchema";
import { useAddStockCountLine } from "./useAddStockCountLine";

type Props = {
  baseline: GetStockCountInventorySnapshotResult;
  onRecorded: (result: AddStockCountLineResult) => void;
  onDiscard: () => void;
  onConflict: (message: string) => void;
  onBusyChange: (busy: boolean) => void;
};

export function AddStockCountLineForm({
  baseline,
  onRecorded,
  onDiscard,
  onConflict,
  onBusyChange,
}: Props) {
  const id = useId();
  const submitting = useRef(false);
  const mutation = useAddStockCountLine();

  const {
    register,
    handleSubmit,
    setError,
    formState: { errors, isSubmitting },
  } = useForm<AddStockCountLineFormValues>({
    resolver: zodResolver(addStockCountLineSchema),
    mode: "onBlur",
    defaultValues: {
      notes: "",
    },
  });

  const busy = isSubmitting || mutation.isPending;

  async function onSubmit(values: AddStockCountLineFormValues) {
    if (submitting.current) return;

    submitting.current = true;
    onBusyChange(true);

    try {
      const result = await mutation.mutateAsync({
        stockCountId: baseline.stockCountId,
        request: {
          expectedVersion: baseline.stockCountVersion,
          inventoryId: baseline.inventoryId,
          expectedInventoryVersion: baseline.inventoryVersion,
          countedQuantity: values.countedQuantity,
          notes: values.notes,
        },
      });

      onRecorded(result);
    } catch (error) {
      if (error instanceof ApiError) {
        if (error.status === 409) {
          onConflict(error.message);
          return;
        }

        if (error.status === 400) {
          const serverErrors = error.problem?.errors;

          for (const [field, serverField] of [
            ["countedQuantity", "CountedQuantity"],
            ["notes", "Notes"],
          ] as const) {
            const messages =
              serverErrors?.[field] ?? serverErrors?.[serverField];

            if (messages?.length) {
              setError(field, {
                type: "server",
                message: messages.join(" "),
              });
            }
          }
        }
      }
    } finally {
      submitting.current = false;
      onBusyChange(false);
    }
  }

  return (
    <form
      aria-labelledby={`${id}-heading`}
      className="space-y-4"
      noValidate
      onSubmit={(event) => {
        void handleSubmit(onSubmit)(event);
      }}
    >
      <div className="space-y-1">
        <h4 id={`${id}-heading`} className="font-semibold">
          Physical observation
        </h4>
        <p className="text-sm text-muted-foreground">
          Enter what you physically counted. Zero is valid. Recording this
          observation does not adjust stock.
        </p>
      </div>

      <fieldset disabled={busy} className="space-y-4">
        <div className="max-w-xs space-y-2">
          <Label htmlFor={`${id}-quantity`}>Physical quantity counted</Label>
          <Input
            id={`${id}-quantity`}
            type="number"
            min={0}
            max={2_147_483_647}
            step={1}
            {...register("countedQuantity", { valueAsNumber: true })}
            aria-invalid={Boolean(errors.countedQuantity)}
            aria-describedby={
              errors.countedQuantity ? `${id}-quantity-error` : undefined
            }
          />
          {errors.countedQuantity && (
            <p
              id={`${id}-quantity-error`}
              role="alert"
              className="text-sm text-destructive"
            >
              {errors.countedQuantity.message}
            </p>
          )}
        </div>

        <div className="space-y-2">
          <Label htmlFor={`${id}-notes`}>Observation notes</Label>
          <textarea
            id={`${id}-notes`}
            rows={3}
            {...register("notes")}
            aria-invalid={Boolean(errors.notes)}
            aria-describedby={errors.notes ? `${id}-notes-error` : undefined}
            className="w-full rounded-lg border border-input bg-card px-3 py-2 text-sm focus-visible:outline-2 focus-visible:outline-offset-2 disabled:opacity-50"
          />
          {errors.notes && (
            <p
              id={`${id}-notes-error`}
              role="alert"
              className="text-sm text-destructive"
            >
              {errors.notes.message}
            </p>
          )}
        </div>

        {mutation.isError && (
          <p role="alert" className="text-sm text-destructive">
            {mutation.error.message}
          </p>
        )}

        <div className="flex flex-wrap gap-3">
          <Button type="submit" disabled={busy} className="min-h-11">
            {busy ? "Recording…" : "Record observation"}
          </Button>
          <Button
            type="button"
            variant="outline"
            disabled={busy}
            onClick={onDiscard}
            className="min-h-11"
          >
            Discard snapshot
          </Button>
        </div>
      </fieldset>
    </form>
  );
}
