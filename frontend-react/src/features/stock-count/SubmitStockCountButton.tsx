import { useRef } from "react";
import { Button } from "@/components/ui/button";
import type { StockCountDetailsDto } from "@/types/api";
import { useSubmitStockCount } from "./useSubmitStockCount";

export function SubmitStockCountButton({
  count,
}: {
  count: StockCountDetailsDto;
}) {
  const mutation = useSubmitStockCount();
  const submitting = useRef(false);

  async function submit() {
    if (submitting.current || mutation.isPending) return;

    const confirmed = window.confirm(
      "Submit this stock count for review?\n\n" +
        "Physical observations cannot be edited after submission. " +
        "Inventory will not change yet.",
    );

    if (!confirmed) return;

    submitting.current = true;

    try {
      await mutation.mutateAsync({
        stockCountId: count.id,
        expectedVersion: count.version,
      });
    } catch {
      // The mutation exposes the error for display below.
    } finally {
      submitting.current = false;
    }
  }

  return (
    <div className="space-y-3 border-t pt-6">
      <p className="text-sm text-muted-foreground">
        Check all physical observations before submitting them for review.
      </p>

      <Button
        type="button"
        disabled={mutation.isPending || count.lines.length === 0}
        onClick={() => void submit()}
      >
        {mutation.isPending ? "Submitting…" : "Submit for review"}
      </Button>

      {count.lines.length === 0 && (
        <p className="text-sm text-muted-foreground">
          Record at least one physical observation before submitting.
        </p>
      )}

      {mutation.isError && (
        <p role="alert" className="text-sm text-destructive">
          {mutation.error.message}
        </p>
      )}
    </div>
  );
}
