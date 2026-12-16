import { Link } from "react-router";
import { usePermissions } from "@/features/auth/usePermissions";
import type { InventoryMovementDto } from "@/types/api";

export function MovementSourceLink({
  movement,
}: {
  movement: InventoryMovementDto;
}) {
  const { can } = usePermissions();

  let source:
    | {
        path: string;
        label: string;
        reference: string;
      }
    | undefined;

  if (
    movement.stockCountId &&
    movement.stockCountLineId &&
    can("StockCounts.Read")
  ) {
    source = {
      path: `/stock-counts/${encodeURIComponent(movement.stockCountId)}`,
      label: "Open stock count",
      reference: `Observation: ${movement.stockCountLineId}`,
    };
  } else if (
    movement.goodsReceiptId &&
    movement.purchaseOrderId &&
    can("PurchaseOrders.Read")
  ) {
    source = {
      path: `/purchase-orders/${encodeURIComponent(movement.purchaseOrderId)}`,
      label: "Open purchase order and receipt history",
      reference: `Goods receipt: ${movement.goodsReceiptId}`,
    };
  } else if (movement.transferId && can("Transfers.Read")) {
    source = {
      path: `/transfers/${encodeURIComponent(movement.transferId)}`,
      label: movement.transferReceiptId
        ? "Open transfer and receipt history"
        : "Open dispatched transfer",
      reference: movement.transferReceiptId
        ? `Transfer receipt: ${movement.transferReceiptId}`
        : `Transfer: ${movement.transferId}`,
    };
  } else if (movement.stockReservationId && can("Inventory.Read")) {
    source = {
      path: `/stock-reservations/${encodeURIComponent(
        movement.stockReservationId,
      )}`,
      label: "Open fulfilled reservation",
      reference: `Reservation: ${movement.stockReservationId}`,
    };
  }

  if (!source) return null;

  return (
    <div className="space-y-1">
      <Link
        to={source.path}
        className="inline-flex min-h-11 items-center rounded-sm text-sm font-medium text-primary underline underline-offset-4 focus-visible:outline-2 focus-visible:outline-offset-4"
      >
        {source.label}
        <span className="sr-only">
          {" "}
          for {movement.productName} at {movement.warehouseName}
        </span>
      </Link>

      <p className="text-xs text-muted-foreground wrap-break-word">
        {source.reference}
      </p>
    </div>
  );
}
