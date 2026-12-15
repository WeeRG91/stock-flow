import type { StockCountDetailsDto } from "@/types/api";
import { usePermissions } from "../auth/usePermissions";
import { RemoveStockCountLineButton } from "./RemoveStockCountLineButton";

export function StockCountObservations({
  count,
}: {
  count: StockCountDetailsDto;
}) {
  const { can } = usePermissions();

  const canRemove = count.status === 1 && can("StockCounts.Manage");

  return (
    <section
      aria-labelledby="stock-count-observations-heading"
      className="space-y-4 border-t pt-6"
    >
      <h3 id="stock-count-observations-heading" className="font-semibold">
        Physical observations
      </h3>

      {count.lines.length === 0 ? (
        <p className="text-sm text-muted-foreground">
          No physical observations have been recorded yet.
        </p>
      ) : (
        <>
          <p role="status" className="text-sm text-muted-foreground">
            {count.lines.length} physical{" "}
            {count.lines.length === 1 ? "observation" : "observations"}{" "}
            recorded.
          </p>

          <ul className="divide-y rounded-xl border">
            {count.lines.map((line) => (
              <li key={line.id} className="space-y-4 p-4 sm:p-6">
                <div>
                  <h4 className="font-medium wrap-break-word">
                    {line.productName}
                  </h4>
                  <p className="mt-1 text-xs text-muted-foreground">
                    {line.productSku}
                  </p>
                </div>

                <dl className="grid gap-4 text-sm sm:grid-cols-3">
                  <div>
                    <dt className="text-muted-foreground">Captured quantity</dt>
                    <dd className="mt-1 font-semibold tabular-nums">
                      {line.capturedQuantityOnHand}
                    </dd>
                  </div>

                  <div>
                    <dt className="text-muted-foreground">
                      Physically counted
                    </dt>
                    <dd className="mt-1 font-semibold tabular-nums">
                      {line.countedQuantity}
                    </dd>
                  </div>

                  <div>
                    <dt className="text-muted-foreground">Variance</dt>
                    <dd
                      className={`mt-1 font-semibold tabular-nums ${
                        line.variance < 0
                          ? "text-destructive"
                          : line.variance > 0
                            ? "text-emerald-700"
                            : "text-muted-foreground"
                      }`}
                    >
                      {line.variance > 0 ? `+${line.variance}` : line.variance}
                    </dd>
                  </div>
                </dl>

                <p className="text-sm whitespace-pre-wrap wrap-break-word">
                  {line.notes}
                </p>

                <div className="space-y-1 text-xs text-muted-foreground">
                  <p>
                    Recorded{" "}
                    <time dateTime={line.countedAt}>
                      {new Date(line.countedAt).toLocaleString()}
                    </time>
                  </p>
                  <p className="wrap-break-word">
                    Counting employee ID: {line.countedByUserId}
                  </p>
                </div>

                {line.stockMovementId && (
                  <p className="text-xs text-muted-foreground wrap-break-word">
                    Adjustment movement: {line.stockMovementId}
                  </p>
                )}

                {canRemove && (
                  <RemoveStockCountLineButton
                    stockCountId={count.id}
                    lineId={line.id}
                    productName={line.productName}
                    expectedVersion={count.version}
                  />
                )}
              </li>
            ))}
          </ul>
        </>
      )}
    </section>
  );
}
