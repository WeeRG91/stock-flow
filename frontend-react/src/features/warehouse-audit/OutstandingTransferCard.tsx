import { Link } from "react-router";
import { usePermissions } from "@/features/auth/usePermissions";
import type { OutstandingTransferLineDto } from "@/types/api";

export function OutstandingTransferCard({
  item,
}: {
  item: OutstandingTransferLineDto;
}) {
  const { can } = usePermissions();

  const metrics = [
    { label: "Dispatched", value: item.dispatchedQuantity },
    { label: "Received", value: item.receivedQuantity },
    { label: "In transit", value: item.inTransitQuantity },
  ];

  return (
    <article className="space-y-5 rounded-xl border bg-card p-4 sm:p-6">
      <div className="space-y-1">
        <h3 className="font-semibold wrap-break-word">{item.productName}</h3>
        <p className="text-sm text-muted-foreground wrap-break-word">
          {item.productSku}
        </p>
      </div>

      <dl className="grid gap-4 text-sm sm:grid-cols-2">
        <div>
          <dt className="text-muted-foreground">Source warehouse</dt>
          <dd className="mt-1 font-medium wrap-break-word">
            {item.sourceWarehouseName} · {item.sourceWarehouseCode}
          </dd>
        </div>

        <div>
          <dt className="text-muted-foreground">Destination warehouse</dt>
          <dd className="mt-1 font-medium wrap-break-word">
            {item.destinationWarehouseName} · {item.destinationWarehouseCode}
          </dd>
        </div>
      </dl>

      <dl className="grid gap-4 text-sm sm:grid-cols-3">
        {metrics.map((metric) => (
          <div key={metric.label}>
            <dt className="text-muted-foreground">{metric.label}</dt>
            <dd className="mt-1 font-semibold tabular-nums">
              {metric.value.toLocaleString()}
            </dd>
          </div>
        ))}
      </dl>

      <div className="space-y-2 border-t pt-4 text-sm">
        <p>
          <span className="text-muted-foreground">Dispatched: </span>
          {item.dispatchedAt ? (
            <time dateTime={item.dispatchedAt}>
              {new Date(item.dispatchedAt).toLocaleString()}
            </time>
          ) : (
            "Not recorded"
          )}
        </p>

        <p className="wrap-break-word">
          <span className="text-muted-foreground">Dispatched by user: </span>
          {item.dispatchedByUserId ?? "Not recorded"}
        </p>

        <p className="text-xs text-muted-foreground wrap-break-word">
          Transfer line: {item.transferLineId}
        </p>
      </div>

      {can("Transfers.Read") && (
        <Link
          to={`/transfers/${encodeURIComponent(item.transferId)}`}
          className="inline-flex min-h-11 items-center rounded-sm text-sm font-medium text-primary underline underline-offset-4 focus-visible:outline-2 focus-visible:outline-offset-4"
        >
          Open transfer and receipt history
          <span className="sr-only"> for {item.productName}</span>
        </Link>
      )}
    </article>
  );
}
