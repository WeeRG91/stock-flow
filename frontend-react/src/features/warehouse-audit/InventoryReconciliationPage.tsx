import { useState } from "react";
import { Link } from "react-router";
import { PageHeader } from "@/components/PageHeader";
import { FeedbackPanel } from "@/components/FeedbackPanel";
import { Button } from "@/components/ui/button";
import { usePermissions } from "@/features/auth/usePermissions";
import { AuditCatalogFilters } from "./AuditCatalogFilters";
import { InventoryReconciliationCard } from "./InventoryReconciliationCard";
import { useInventoryReconciliation } from "./useInventoryReconciliation";

export function InventoryReconciliationPage() {
  const { can } = usePermissions();

  return (
    <div className="space-y-6">
      <PageHeader
        title="Inventory reconciliation"
        description="Compare current reservation records and inspect the available stock evidence."
      />

      <Link
        to="/warehouse-audit"
        className="inline-flex min-h-11 items-center rounded-sm text-sm text-primary underline underline-offset-4 focus-visible:outline-2 focus-visible:outline-offset-4"
      >
        Back to movement history
      </Link>

      {can("Inventory.Read") ? (
        <ReconciliationContent />
      ) : (
        <FeedbackPanel title="Access restricted">
          <p>You do not have permission to view inventory reconciliation.</p>
        </FeedbackPanel>
      )}
    </div>
  );
}

function ReconciliationContent() {
  const [pageNumber, setPageNumber] = useState(1);
  const [productId, setProductId] = useState("");
  const [warehouseId, setWarehouseId] = useState("");
  const pageSize = 20;

  const query = useInventoryReconciliation({
    pageNumber,
    pageSize,
    productId: productId || undefined,
    warehouseId: warehouseId || undefined,
  });

  const totalPages = Math.max(
    1,
    Math.ceil((query.data?.totalCount ?? 0) / pageSize),
  );

  return (
    <div className="space-y-6">
      <section
        aria-label="Reconciliation filters"
        className="grid gap-4 rounded-xl border bg-card p-4 sm:grid-cols-2 sm:p-6"
      >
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

        <div className="sm:col-span-2">
          <Button
            type="button"
            variant="outline"
            onClick={() => {
              setProductId("");
              setWarehouseId("");
              setPageNumber(1);
            }}
          >
            Clear filters
          </Button>
        </div>
      </section>

      {query.isPending ? (
        <FeedbackPanel title="Loading reconciliation" role="status">
          <p>Fetching current balances and comparison records…</p>
        </FeedbackPanel>
      ) : query.isError ? (
        <FeedbackPanel title="Couldn't load reconciliation" role="alert">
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
      ) : (
        <section
          aria-labelledby="reconciliation-results-heading"
          className="space-y-4"
        >
          <h2
            id="reconciliation-results-heading"
            className="text-lg font-semibold"
          >
            Balances and evidence
          </h2>

          <p role="status" className="text-sm text-muted-foreground">
            Showing {query.data.items.length} of {query.data.totalCount}{" "}
            matching inventory balances.
          </p>

          <p className="text-sm text-muted-foreground">
            These checks describe current records. In-transit stock is separate
            from warehouse on-hand inventory.
          </p>

          {query.data.items.length === 0 ? (
            <FeedbackPanel title="No matching inventory balances">
              <p>No existing inventory balances match these filters.</p>
            </FeedbackPanel>
          ) : (
            <ul className="space-y-4">
              {query.data.items.map((item) => (
                <li key={item.inventoryId}>
                  <InventoryReconciliationCard item={item} />
                </li>
              ))}
            </ul>
          )}

          <nav
            aria-label="Reconciliation pagination"
            className="flex flex-wrap items-center justify-between gap-3"
          >
            <Button
              type="button"
              variant="outline"
              className="min-h-11"
              disabled={pageNumber <= 1 || query.isFetching}
              onClick={() => setPageNumber((page) => page - 1)}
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
              onClick={() => setPageNumber((page) => page + 1)}
            >
              Next
            </Button>
          </nav>
        </section>
      )}
    </div>
  );
}
