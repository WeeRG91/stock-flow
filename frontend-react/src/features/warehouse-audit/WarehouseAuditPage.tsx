import { PageHeader } from "@/components/PageHeader";
import { FeedbackPanel } from "@/components/FeedbackPanel";
import { Button } from "@/components/ui/button";
import { usePermissions } from "@/features/auth/usePermissions";
import { useInventoryMovements } from "./useInventoryMovements";
import type { StockMovementType } from "@/types/api";
import { useState } from "react";
import { AuditCatalogFilters } from "./AuditCatalogFilters";
import { AuditDateFilters, type AuditDateRange } from "./AuditDateFilters";
import { MovementSourceLink } from "./MovementSourceLink";
import { Link } from "react-router";

const movementLabels: Record<StockMovementType, string> = {
  1: "Receipt",
  2: "Removal",
  3: "Adjustment",
};

export function WarehouseAuditPage() {
  const { can } = usePermissions();

  const [pageNumber, setPageNumber] = useState(1);
  const [type, setType] = useState<StockMovementType>();
  const [productId, setProductId] = useState("");
  const [warehouseId, setWarehouseId] = useState("");
  const [fromDate, setFromDate] = useState("");
  const [toDate, setToDate] = useState("");
  const [dateRange, setDateRange] = useState<AuditDateRange>({});
  const [dateFormKey, setDateFormKey] = useState(0);

  return (
    <div className="space-y-6">
      <PageHeader
        title="Warehouse audit"
        description="Investigate recorded inventory movements and their available evidence."
        actions={
          <div className="flex flex-wrap gap-3">
            {can("Inventory.Read") && (
              <Link
                to="/warehouse-audit/reconciliation"
                className="inline-flex min-h-11 items-center rounded-md border bg-card px-4 text-sm font-medium hover:bg-muted focus-visible:outline-2 focus-visible:outline-offset-4"
              >
                Inventory reconciliation
              </Link>
            )}

            {can("Transfers.Read") && (
              <Link
                to="/warehouse-audit/outstanding-transfers"
                className="inline-flex min-h-11 items-center rounded-md border bg-card px-4 text-sm font-medium hover:bg-muted focus-visible:outline-2 focus-visible:outline-offset-4"
              >
                Outstanding transfers
              </Link>
            )}
          </div>
        }
      />

      {can("Inventory.Read") ? (
        <>
          <section
            aria-label="Movement filters"
            className="grid gap-4 rounded-xl border bg-card p-4 sm:grid-cols-2 sm:p-6 xl:grid-cols-3"
          >
            <div className="min-w-0 space-y-2">
              <label
                htmlFor="audit-movement-type"
                className="text-sm font-medium"
              >
                Movement type
              </label>

              <select
                id="audit-movement-type"
                value={type ?? ""}
                className="min-h-11 w-full rounded-md border bg-background px-3 text-sm focus-visible:outline-2 focus-visible:outline-offset-2"
                onChange={(event) => {
                  const value = event.target.value;

                  setType(
                    value === ""
                      ? undefined
                      : (Number(value) as StockMovementType),
                  );
                  setPageNumber(1);
                }}
              >
                <option value="">All movement types</option>
                <option value="1">Receipt</option>
                <option value="2">Removal</option>
                <option value="3">Adjustment</option>
              </select>
            </div>

            <AuditCatalogFilters
              productId={productId}
              warehouseId={warehouseId}
              onProductChange={(value) => {
                setProductId(value);
                setPageNumber(1);
              }}
              onWarehouseChange={(value) => {
                setWarehouseId(value);
                setPageNumber(1);
              }}
            />

            <AuditDateFilters
              key={dateFormKey}
              fromDate={fromDate}
              toDate={toDate}
              onFromChange={setFromDate}
              onToChange={setToDate}
              onApply={(range) => {
                setDateRange(range);
                setPageNumber(1);
              }}
            />

            <div className="sm:col-span-2 xl:col-span-3">
              <Button
                type="button"
                variant="outline"
                onClick={() => {
                  setType(undefined);
                  setProductId("");
                  setWarehouseId("");
                  setFromDate("");
                  setToDate("");
                  setDateRange({});
                  setPageNumber(1);
                  setDateFormKey((value) => value + 1);
                }}
              >
                Clear filters
              </Button>
            </div>
          </section>

          <MovementList
            pageNumber={pageNumber}
            type={type}
            productId={productId}
            warehouseId={warehouseId}
            dateRange={dateRange}
            onPageChange={setPageNumber}
          />
        </>
      ) : (
        <FeedbackPanel title="Access restricted">
          <p>You do not have permission to view inventory movements.</p>
        </FeedbackPanel>
      )}
    </div>
  );
}

type MovementListProps = {
  pageNumber: number;
  type?: StockMovementType;
  productId: string;
  warehouseId: string;
  dateRange: AuditDateRange;
  onPageChange: (pageNumber: number) => void;
};

function MovementList({
  pageNumber,
  type,
  productId,
  warehouseId,
  dateRange,
  onPageChange,
}: MovementListProps) {
  const pageSize = 20;

  const query = useInventoryMovements({
    pageNumber,
    pageSize,
    type,
    productId: productId || undefined,
    warehouseId: warehouseId || undefined,
    from: dateRange.from,
    to: dateRange.to,
  });

  if (query.isPending) {
    return (
      <FeedbackPanel title="Loading movement history" role="status">
        <p>Fetching recorded inventory movements…</p>
      </FeedbackPanel>
    );
  }

  if (query.isError) {
    return (
      <FeedbackPanel title="Couldn't load movement history" role="alert">
        <p>{query.error.message}</p>
        <Button
          type="button"
          variant="outline"
          disabled={query.isFetching}
          onClick={() => void query.refetch()}
        >
          Try again
        </Button>
      </FeedbackPanel>
    );
  }

  const totalPages = Math.max(1, Math.ceil(query.data.totalCount / pageSize));

  return (
    <section aria-label="Inventory movement history" className="space-y-4">
      <p role="status" className="text-sm text-muted-foreground">
        Showing {query.data.items.length} of {query.data.totalCount} recorded
        movements.
      </p>

      <p className="text-sm text-muted-foreground">
        Product and warehouse names are current labels. Recorded movements alone
        do not prove that historical stock information is complete.
      </p>

      {query.data.items.length === 0 ? (
        <FeedbackPanel title="No matching movements">
          <p>No recorded movements match the selected filters.</p>
        </FeedbackPanel>
      ) : (
        <ul className="divide-y rounded-xl border bg-card">
          {query.data.items.map((movement) => (
            <li key={movement.id} className="space-y-3 p-4 sm:p-6">
              <div className="flex flex-wrap items-start justify-between gap-3">
                <div className="min-w-0">
                  <h2 className="font-semibold wrap-break-word">
                    {movement.productName}
                  </h2>
                  <p className="text-xs text-muted-foreground">
                    {movement.sku} · {movement.warehouseCode}
                  </p>
                </div>

                <span className="font-semibold tabular-nums">
                  {movement.quantityChange > 0 ? "+" : ""}
                  {movement.quantityChange}
                </span>
              </div>

              <p className="text-sm">
                {movementLabels[movement.type]} ·{" "}
                <time dateTime={movement.occurredAt}>
                  {new Date(movement.occurredAt).toLocaleString()}
                </time>
              </p>

              <p className="text-sm whitespace-pre-wrap wrap-break-word">
                {movement.reason}
              </p>

              <p className="text-xs text-muted-foreground wrap-break-word">
                {movement.actorUserId
                  ? `Employee ID: ${movement.actorUserId}`
                  : "Acting employee not recorded in structured movement evidence."}
              </p>

              <MovementSourceLink movement={movement} />
            </li>
          ))}
        </ul>
      )}

      <nav
        aria-label="Movement history pagination"
        className="flex flex-wrap items-center justify-between gap-3"
      >
        <Button
          type="button"
          variant="outline"
          className="min-h-11"
          disabled={pageNumber <= 1 || query.isFetching}
          onClick={() => onPageChange(pageNumber - 1)}
        >
          Previous
        </Button>

        <p role="status" className="text-sm text-muted-foreground">
          Page {pageNumber} of {totalPages}
        </p>

        <Button
          type="button"
          variant="outline"
          className="min-h-11"
          disabled={pageNumber >= totalPages || query.isFetching}
          onClick={() => onPageChange(pageNumber + 1)}
        >
          Next
        </Button>
      </nav>
    </section>
  );
}
