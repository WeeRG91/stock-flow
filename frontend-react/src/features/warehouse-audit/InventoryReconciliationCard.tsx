import type {
  InventoryReconciliationDto,
  ReconciliationStatus,
} from "@/types/api";

const statusLabels: Record<ReconciliationStatus, string> = {
  1: "Match",
  2: "Mismatch",
  3: "Insufficient evidence",
};

const statusStyles: Record<ReconciliationStatus, string> = {
  1: "border-emerald-700/20 bg-emerald-50 text-emerald-800",
  2: "border-destructive/20 bg-destructive/10 text-destructive",
  3: "border-border bg-muted text-muted-foreground",
};

export function InventoryReconciliationCard({
  item,
}: {
  item: InventoryReconciliationDto;
}) {
  const metrics = [
    { label: "On hand", value: item.quantityOnHand },
    { label: "Reserved balance", value: item.quantityReserved },
    { label: "Available", value: item.quantityAvailable },
    {
      label: "Active reservation quantities",
      value: item.activeReservationQuantity,
    },
    {
      label: "Reserved minus active reservations",
      value: item.reservationDifference,
    },
  ];

  return (
    <article className="space-y-5 rounded-xl border bg-card p-4 sm:p-6">
      <div className="space-y-1">
        <h3 className="font-semibold wrap-break-word">{item.productName}</h3>

        <p className="text-sm text-muted-foreground wrap-break-word">
          {item.sku} · {item.warehouseName} · {item.warehouseCode}
        </p>
      </div>

      <div className="flex flex-wrap items-center justify-between gap-3">
        <h4 className="text-sm font-medium">Reservation consistency</h4>

        <span
          className={`rounded-full border px-3 py-1 text-xs font-medium ${
            statusStyles[item.reservationStatus]
          }`}
        >
          {statusLabels[item.reservationStatus]}
        </span>
      </div>

      <dl className="grid gap-4 text-sm sm:grid-cols-2 xl:grid-cols-3">
        {metrics.map((metric) => (
          <div key={metric.label}>
            <dt className="text-muted-foreground">{metric.label}</dt>
            <dd className="mt-1 font-semibold tabular-nums">
              {metric.value.toLocaleString()}
            </dd>
          </div>
        ))}
      </dl>

      <p className="text-sm text-muted-foreground">
        This comparison checks the reserved balance against Active reservation
        records. A match does not verify physical stock.
      </p>

      <div className="space-y-4 border-t pt-4">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <h4 className="text-sm font-medium">Movement-history evidence</h4>

          <span
            className={`rounded-full border px-3 py-1 text-xs font-medium ${
              statusStyles[item.movementHistoryStatus]
            }`}
          >
            {statusLabels[item.movementHistoryStatus]}
          </span>
        </div>

        <dl className="grid gap-4 text-sm sm:grid-cols-2">
          <div>
            <dt className="text-muted-foreground">Recorded movements</dt>
            <dd className="mt-1 font-semibold tabular-nums">
              {item.recordedMovementCount.toLocaleString()}
            </dd>
          </div>

          <div>
            <dt className="text-muted-foreground">
              Sum of recorded quantity changes
            </dt>
            <dd className="mt-1 font-semibold tabular-nums">
              {item.recordedMovementQuantityChange.toLocaleString()}
            </dd>
          </div>
        </dl>

        <p className="text-sm text-muted-foreground">
          No trusted opening balance or complete-history guarantee is available.
          This recorded total is not a verified expected stock balance.
        </p>
      </div>
    </article>
  );
}
