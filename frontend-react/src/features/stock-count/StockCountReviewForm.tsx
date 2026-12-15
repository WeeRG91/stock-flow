import { useId, useRef } from "react";
import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { z } from "zod";
import { Button } from "@/components/ui/button";
import type { StockCountDetailsDto } from "@/types/api";
import { useReviewStockCount } from "./useReviewStockCount";

const reviewSchema = z.object({
  reason: z.string().trim().min(1, "Enter a review reason."),
});

type ReviewValues = z.infer<typeof reviewSchema>;
type Decision = "approve" | "reject";

export function StockCountReviewForm({
  count,
}: {
  count: StockCountDetailsDto;
}) {
  const id = useId();
  const submitting = useRef(false);
  const mutation = useReviewStockCount();

  const {
    register,
    handleSubmit,
    formState: { errors, isSubmitting },
  } = useForm<ReviewValues>({
    resolver: zodResolver(reviewSchema),
    mode: "onBlur",
    defaultValues: { reason: "" },
  });

  const busy = isSubmitting || mutation.isPending;

  async function review(values: ReviewValues, decision: Decision) {
    if (submitting.current || mutation.isPending) return;

    const confirmed = window.confirm(
      decision === "approve"
        ? "Approve this stock count? Inventory will change only when it is applied."
        : "Reject this stock count? Its observations will remain in history.",
    );

    if (!confirmed) return;

    submitting.current = true;

    try {
      await mutation.mutateAsync({
        stockCountId: count.id,
        decision,
        request: {
          expectedVersion: count.version,
          reason: values.reason,
        },
      });
    } catch {
      // The mutation exposes the error for display below.
    } finally {
      submitting.current = false;
    }
  }

  return (
    <form
      noValidate
      className="space-y-4"
      onSubmit={(event) => {
        event.preventDefault();
      }}
    >
      <div className="space-y-2">
        <label htmlFor={`${id}-reason`} className="text-sm font-medium">
          Review reason
        </label>

        <textarea
          id={`${id}-reason`}
          rows={3}
          disabled={busy}
          aria-invalid={Boolean(errors.reason)}
          aria-describedby={errors.reason ? `${id}-reason-error` : undefined}
          className="w-full rounded-md border bg-background px-3 py-2 text-sm focus-visible:outline-2 focus-visible:outline-offset-2 disabled:opacity-50"
          {...register("reason")}
        />

        {errors.reason && (
          <p
            id={`${id}-reason-error`}
            role="alert"
            className="text-sm text-destructive"
          >
            {errors.reason.message}
          </p>
        )}
      </div>

      <div className="flex flex-wrap gap-3">
        <Button
          type="button"
          disabled={busy}
          onClick={() => {
            void handleSubmit((values) => review(values, "approve"))();
          }}
        >
          {busy && mutation.variables?.decision === "approve"
            ? "Approving…"
            : "Approve count"}
        </Button>

        <Button
          type="button"
          variant="destructive"
          disabled={busy}
          onClick={() => {
            void handleSubmit((values) => review(values, "reject"))();
          }}
        >
          {busy && mutation.variables?.decision === "reject"
            ? "Rejecting…"
            : "Reject count"}
        </Button>
      </div>

      {mutation.isError && (
        <p role="alert" className="text-sm text-destructive">
          {mutation.error.message}
        </p>
      )}
    </form>
  );
}
