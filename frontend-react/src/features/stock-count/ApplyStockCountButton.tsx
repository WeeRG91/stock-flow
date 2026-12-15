import { useRef } from "react";
import { Button } from "@/components/ui/button";
import type { StockCountDetailsDto } from "@/types/api";
import { useApplyStockCount } from "./useApplyStockCount";

export function ApplyStockCountButton({
  count,
}: {
  count: StockCountDetailsDto;
}) {
  const mutation = useApplyStockCount();
  const submitting = useRef(false);

  const changedLines = count.lines.filter((line) => line.variance !== 0).length;

  async function apply() {
    if (submitting.current || mutation.isPending) return;

    const confirmed = window.confirm(
      `Apply stock count "${count.reference}"?\n\n` +
        `${changedLines} inventory balance(s) will be adjusted. ` +
        "This action cannot be undone through this counting session.",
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
    <section
      aria-labelledby="stock-count-apply-heading"
      className="space-y-3 border-t pt-6"
    >
      <h3 id="stock-count-apply-heading" className="font-semibold">
        Apply approved count
      </h3>

      <p className="text-sm text-muted-foreground">
        Applying this count updates inventory to the approved physical
        quantities. Reserved quantities remain unchanged.
      </p>

      <Button
        type="button"
        disabled={mutation.isPending}
        onClick={() => void apply()}
      >
        {mutation.isPending ? "Applying…" : "Apply adjustments"}
      </Button>

      {mutation.isError && (
        <p role="alert" className="text-sm text-destructive">
          {mutation.error.message}
        </p>
      )}
    </section>
  );
}
