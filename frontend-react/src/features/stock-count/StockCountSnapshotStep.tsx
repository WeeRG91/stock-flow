import { FeedbackPanel } from "@/components/FeedbackPanel";
import { Button } from "@/components/ui/button";
import { useInventory } from "@/features/inventory/useInventory";
import { useStockCountInventorySnapshot } from "./useStockCountInventorySnapshot";
import type { AddStockCountLineResult } from "@/types/api";
import { useState } from "react";
import { AddStockCountLineForm } from "./AddStockCountLineForm";

type Props = {
  stockCountId: string;
  warehouseId: string;
  productId: string;
  onRecorded: (result: AddStockCountLineResult) => void;
  onBusyChange: (busy: boolean) => void;
};

export function StockCountSnapshotStep({
  stockCountId,
  warehouseId,
  productId,
  onRecorded,
  onBusyChange,
}: Props) {
  const inventory = useInventory(1, 1, { productId, warehouseId });
  const snapshot = useStockCountInventorySnapshot();

  const [conflict, setConflict] = useState<string | null>(null);

  if (snapshot.isSuccess) {
    const baseline = snapshot.data;

    return (
      <section aria-label="Captured inventory snapshot" className="space-y-4">
        <p role="status" className="text-sm font-medium">
          Snapshot captured for {baseline.productName}.
        </p>

        <dl className="grid gap-4 text-sm sm:grid-cols-2">
          <div>
            <dt className="text-muted-foreground">Captured quantity on hand</dt>
            <dd className="mt-1 font-semibold tabular-nums">
              {baseline.quantityOnHand}
            </dd>
          </div>
          <div>
            <dt className="text-muted-foreground">Reserved quantity</dt>
            <dd className="mt-1 font-semibold tabular-nums">
              {baseline.quantityReserved}
            </dd>
          </div>
        </dl>

        <AddStockCountLineForm
          baseline={baseline}
          onRecorded={onRecorded}
          onBusyChange={onBusyChange}
          onDiscard={() => {
            snapshot.reset();
            setConflict(null);
          }}
          onConflict={(message) => {
            setConflict(
              `${message} Capture a fresh snapshot and recount before recording.`,
            );
            snapshot.reset();
          }}
        />
      </section>
    );
  }

  if (inventory.isPending) {
    return (
      <FeedbackPanel title="Loading inventory balance" role="status">
        <p>Checking this product in the count's warehouse…</p>
      </FeedbackPanel>
    );
  }

  if (inventory.isError) {
    return (
      <FeedbackPanel title="Couldn't load inventory" role="alert">
        <p>{inventory.error.message}</p>
        <Button
          type="button"
          variant="outline"
          disabled={inventory.isFetching}
          onClick={() => void inventory.refetch()}
        >
          Try again
        </Button>
      </FeedbackPanel>
    );
  }

  const balance = inventory.data.items[0];

  if (!balance) {
    return (
      <FeedbackPanel title="No inventory balance">
        <p>
          This product has no inventory balance in the selected warehouse.
          Choose another product.
        </p>
      </FeedbackPanel>
    );
  }

  return (
    <div className="space-y-3">
      <p className="text-sm text-muted-foreground">
        Capture a fresh baseline before physically counting this product.
      </p>

      {snapshot.isError && (
        <p role="alert" className="text-sm text-destructive">
          {snapshot.error.message}
        </p>
      )}

      {conflict && (
        <p role="alert" className="text-sm text-destructive">
          {conflict}
        </p>
      )}

      <Button
        type="button"
        disabled={snapshot.isPending || inventory.isFetching}
        onClick={() =>
          snapshot.mutate({
            stockCountId,
            inventoryId: balance.inventoryId,
          })
        }
      >
        {snapshot.isPending ? "Capturing…" : "Capture inventory snapshot"}
      </Button>
    </div>
  );
}
