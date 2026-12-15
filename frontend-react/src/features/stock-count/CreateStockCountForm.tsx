import { useId, useRef } from "react";
import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { ApiError } from "@/lib/ApiError";
import type { WarehouseDto } from "@/types/api";
import {
  createStockCountSchema,
  type CreateStockCountFormValues,
} from "./createStockCountSchema";
import { useCreateStockCount } from "./useCreateStockCount";

type CreateStockCountFormProps = {
  warehouses: WarehouseDto[];
};

export function CreateStockCountForm({
  warehouses,
}: CreateStockCountFormProps) {
  const id = useId();
  const submitting = useRef(false);
  const mutation = useCreateStockCount();

  const {
    register,
    handleSubmit,
    reset,
    setError,
    formState: { errors, isSubmitting },
  } = useForm<CreateStockCountFormValues>({
    resolver: zodResolver(createStockCountSchema),
    mode: "onBlur",
    defaultValues: {
      warehouseId: "",
      reference: "",
    },
  });

  const busy = isSubmitting || mutation.isPending;

  async function onSubmit(values: CreateStockCountFormValues) {
    if (submitting.current) return;
    submitting.current = true;

    try {
      await mutation.mutateAsync(values);
      reset();
    } catch (error) {
      if (error instanceof ApiError && error.status === 400) {
        const serverErrors = error.problem?.errors;

        for (const [field, serverField] of [
          ["warehouseId", "WarehouseId"],
          ["reference", "Reference"],
        ] as const) {
          const messages = serverErrors?.[field] ?? serverErrors?.[serverField];

          if (messages?.length) {
            setError(field, {
              type: "server",
              message: messages.join(" "),
            });
          }
        }
      }
    } finally {
      submitting.current = false;
    }
  }

  return (
    <form
      aria-labelledby={`${id}-heading`}
      className="space-y-6 rounded-xl border bg-card p-6 shadow-sm"
      noValidate
      onSubmit={(event) => {
        void handleSubmit(onSubmit)(event);
      }}
    >
      <div className="space-y-1">
        <h2 id={`${id}-heading`} className="font-semibold">
          Create Draft stock count
        </h2>
        <p className="text-sm text-muted-foreground">
          Choose a warehouse and reference. Add physical observations afterward.
        </p>
      </div>

      <div className="grid gap-4 md:grid-cols-2">
        <div className="space-y-2">
          <Label htmlFor={`${id}-warehouse`}>Warehouse</Label>
          <select
            id={`${id}-warehouse`}
            {...register("warehouseId")}
            disabled={busy}
            aria-invalid={Boolean(errors.warehouseId)}
            aria-describedby={
              errors.warehouseId ? `${id}-warehouse-error` : undefined
            }
            className="h-11 w-full rounded-lg border border-input bg-card px-3 text-sm focus-visible:outline-2 focus-visible:outline-offset-2 disabled:opacity-50"
          >
            <option value="">Select a warehouse</option>
            {warehouses
              .filter((warehouse) => warehouse.isActive)
              .map((warehouse) => (
                <option key={warehouse.id} value={warehouse.id}>
                  {warehouse.code} — {warehouse.name}
                </option>
              ))}
          </select>
          {errors.warehouseId && (
            <p
              id={`${id}-warehouse-error`}
              role="alert"
              className="text-sm text-destructive"
            >
              {errors.warehouseId.message}
            </p>
          )}
        </div>

        <div className="space-y-2">
          <Label htmlFor={`${id}-reference`}>Reference</Label>
          <Input
            id={`${id}-reference`}
            {...register("reference")}
            disabled={busy}
            aria-invalid={Boolean(errors.reference)}
            aria-describedby={
              errors.reference ? `${id}-reference-error` : undefined
            }
            className="h-11"
          />
          {errors.reference && (
            <p
              id={`${id}-reference-error`}
              role="alert"
              className="text-sm text-destructive"
            >
              {errors.reference.message}
            </p>
          )}
        </div>
      </div>

      {mutation.isError && (
        <p role="alert" className="text-sm text-destructive">
          {mutation.error.message}
        </p>
      )}

      {mutation.isSuccess && (
        <p role="status" className="text-sm text-muted-foreground">
          Draft “{mutation.data.reference}” created successfully.
        </p>
      )}

      <Button type="submit" disabled={busy} className="min-h-11">
        {busy ? "Creating…" : "Create Draft"}
      </Button>
    </form>
  );
}
