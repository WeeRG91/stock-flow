import { useId, useState } from "react";
import { FeedbackPanel } from "@/components/FeedbackPanel";
import { Button } from "@/components/ui/button";
import { Label } from "@/components/ui/label";
import { useProducts } from "@/features/products/useProducts";
import type { StockCountDetailsDto } from "@/types/api";
import { StockCountSnapshotStep } from "./StockCountSnapshotStep";

export function AddStockCountLineSection({
  count,
}: {
  count: StockCountDetailsDto;
}) {
  const id = useId();
  const [productId, setProductId] = useState("");
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState("");
  const products = useProducts();

  if (products.isPending) {
    return (
      <FeedbackPanel title="Preparing observation entry" role="status">
        <p>Loading products…</p>
      </FeedbackPanel>
    );
  }

  if (products.isError) {
    return (
      <FeedbackPanel title="Observation entry unavailable" role="alert">
        <p>{products.error.message}</p>
        <Button
          type="button"
          variant="outline"
          disabled={products.isFetching}
          onClick={() => void products.refetch()}
        >
          Try again
        </Button>
      </FeedbackPanel>
    );
  }

  const eligibleProducts = products.data.filter(
    (product) =>
      product.isActive &&
      !count.lines.some((line) => line.productId === product.id),
  );

  if (eligibleProducts.length === 0) {
    return (
      <FeedbackPanel title="No additional products available">
        {notice && <p role="status">{notice}</p>}

        <p>No active products remain without an observation on this count.</p>
      </FeedbackPanel>
    );
  }

  return (
    <section
      aria-labelledby={`${id}-heading`}
      className="space-y-4 border-t pt-6"
    >
      {notice && (
        <p role="status" className="text-sm text-muted-foreground">
          {notice}
        </p>
      )}

      <h3 id={`${id}-heading`} className="font-semibold">
        Add physical observation
      </h3>

      <div className="max-w-md space-y-2">
        <Label htmlFor={`${id}-product`}>Product</Label>
        <select
          id={`${id}-product`}
          value={
            eligibleProducts.some((product) => product.id === productId)
              ? productId
              : ""
          }
          disabled={busy}
          onChange={(event) => {
            setProductId(event.currentTarget.value);
            setNotice("");
          }}
          className="h-11 w-full rounded-lg border border-input bg-card px-3 text-sm focus-visible:outline-2 focus-visible:outline-offset-2"
        >
          <option value="">Select a product</option>
          {eligibleProducts.map((product) => (
            <option key={product.id} value={product.id}>
              {product.sku} — {product.name}
            </option>
          ))}
        </select>
      </div>

      {productId &&
        eligibleProducts.some((product) => product.id === productId) && (
          <StockCountSnapshotStep
            key={`${count.id}:${productId}`}
            stockCountId={count.id}
            warehouseId={count.warehouseId}
            productId={productId}
            onBusyChange={setBusy}
            onRecorded={(result) => {
              setProductId("");
              setNotice(
                `Observation recorded: ${result.countedQuantity} physically counted. Inventory has not been adjusted.`,
              );
            }}
          />
        )}
    </section>
  );
}
