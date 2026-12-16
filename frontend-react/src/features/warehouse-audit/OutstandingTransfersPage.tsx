import { PageHeader } from "@/components/PageHeader";
import { FeedbackPanel } from "@/components/FeedbackPanel";
import { Button } from "@/components/ui/button";
import { usePermissions } from "@/features/auth/usePermissions";
import { OutstandingTransferCard } from "./OutstandingTransferCard";
import { useOutstandingTransfers } from "./useOutstandingTransfers";
import { useState } from "react";
import { AuditCatalogFilters } from "./AuditCatalogFilters";
import { Link } from "react-router";

export function OutstandingTransfersPage() {
  const { can } = usePermissions();

  return (
    <div className="space-y-6">
      <PageHeader
        title="Outstanding transfers"
        description="Review dispatched stock that has not yet been received at its destination."
      />

      <Link
        to="/warehouse-audit"
        className="inline-flex min-h-11 items-center rounded-sm text-sm text-primary underline underline-offset-4 focus-visible:outline-2 focus-visible:outline-offset-4"
      >
        Back to movement history
      </Link>

      {can("Transfers.Read") ? (
        <OutstandingTransfersContent />
      ) : (
        <FeedbackPanel title="Access restricted">
          <p>You do not have permission to view outstanding transfers.</p>
        </FeedbackPanel>
      )}
    </div>
  );
}

function OutstandingTransfersContent() {
  const [pageNumber, setPageNumber] = useState(1);
  const [productId, setProductId] = useState("");
  const [warehouseId, setWarehouseId] = useState("");
  const pageSize = 20;

  const query = useOutstandingTransfers({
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
        aria-label="Outstanding transfer filters"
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

        <div className="space-y-3 sm:col-span-2">
          <p className="text-sm text-muted-foreground">
            The warehouse filter matches either the source or destination.
          </p>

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
        <FeedbackPanel title="Loading outstanding transfers" role="status">
          <p>Fetching stock currently in transit…</p>
        </FeedbackPanel>
      ) : query.isError ? (
        <FeedbackPanel title="Couldn't load outstanding transfers" role="alert">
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
          aria-labelledby="outstanding-transfers-heading"
          className="space-y-4"
        >
          <h2
            id="outstanding-transfers-heading"
            className="text-lg font-semibold"
          >
            Stock in transit
          </h2>

          <p role="status" className="text-sm text-muted-foreground">
            Showing {query.data.items.length} of {query.data.totalCount}{" "}
            matching outstanding transfer lines.
          </p>

          <p className="text-sm text-muted-foreground">
            In-transit quantities are separate from warehouse on-hand stock.
            Warehouse and product labels reflect the transfer snapshots.
          </p>

          {query.data.items.length === 0 ? (
            <FeedbackPanel title="No matching outstanding transfer lines">
              <p>
                No outstanding lines were returned for this page and these
                filters. Try clearing the filters or returning to a previous
                page.
              </p>
            </FeedbackPanel>
          ) : (
            <ul className="space-y-4">
              {query.data.items.map((item) => (
                <li key={item.transferLineId}>
                  <OutstandingTransferCard item={item} />
                </li>
              ))}
            </ul>
          )}

          <nav
            aria-label="Outstanding transfer pagination"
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
              Page {pageNumber} of {Math.max(pageNumber, totalPages)}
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
