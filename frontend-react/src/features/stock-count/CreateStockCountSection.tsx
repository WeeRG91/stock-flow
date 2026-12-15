import { FeedbackPanel } from "@/components/FeedbackPanel";
import { Button } from "@/components/ui/button";
import { useWarehouses } from "@/features/warehouses/useWarehouses";
import { CreateStockCountForm } from "./CreateStockCountForm";

export function CreateStockCountSection() {
  const warehouses = useWarehouses();

  if (warehouses.isPending) {
    return (
      <FeedbackPanel title="Preparing stock count" role="status">
        <p>Loading warehouses…</p>
      </FeedbackPanel>
    );
  }

  if (warehouses.isError) {
    return (
      <FeedbackPanel title="Creation form unavailable" role="alert">
        <p>{warehouses.error.message}</p>
        <Button
          type="button"
          variant="outline"
          disabled={warehouses.isFetching}
          onClick={() => void warehouses.refetch()}
        >
          Try again
        </Button>
      </FeedbackPanel>
    );
  }

  if (!warehouses.data.some((warehouse) => warehouse.isActive)) {
    return (
      <FeedbackPanel title="Active warehouse required">
        <p>A Draft stock count requires an active warehouse.</p>
      </FeedbackPanel>
    );
  }

  return <CreateStockCountForm warehouses={warehouses.data} />;
}