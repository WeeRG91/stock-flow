import { useRef } from "react";
import { Button } from "@/components/ui/button";
import { useRemoveStockCountLine } from "./useRemoveStockCountLine";

type Props = {
  stockCountId: string;
  lineId: string;
  productName: string;
  expectedVersion: string;
};

export function RemoveStockCountLineButton({
  stockCountId,
  lineId,
  productName,
  expectedVersion,
}: Props) {
  const mutation = useRemoveStockCountLine();
  const submitting = useRef(false);

  async function remove() {
    if (submitting.current || mutation.isPending) return;

    const confirmed = window.confirm(
      `Remove the physical observation for ${productName}?\n\n` +
        "Inventory will not change. You can capture a fresh snapshot and recount.",
    );

    if (!confirmed) return;

    submitting.current = true;

    try {
      await mutation.mutateAsync({
        stockCountId,
        lineId,
        expectedVersion,
      });
    } catch {
      // The mutation exposes the error for display below.
    } finally {
      submitting.current = false;
    }
  }

  return (
    <div className="space-y-2">
      <Button
        type="button"
        variant="outline"
        disabled={mutation.isPending}
        aria-label={`Remove observation for ${productName}`}
        onClick={() => void remove()}
      >
        {mutation.isPending ? "Removing…" : "Remove observation"}
      </Button>

      {mutation.isError && (
        <p role="alert" className="text-sm text-destructive">
          {mutation.error.message}
        </p>
      )}
    </div>
  );
}