import { useState } from "react";
import { PageHeader } from "@/components/PageHeader";
import { FeedbackPanel } from "@/components/FeedbackPanel";
import { Button } from "@/components/ui/button";
import { usePermissions } from "@/features/auth/usePermissions";
import { useStockCounts } from "./useStockCounts";
import { stockCountStatusLabels } from "./stockCountStatus";
import type { StockCountStatus } from "@/types/api";
import { useWarehouses } from "../warehouses/useWarehouses";
import { Label } from "@/components/ui/label";
import { Input } from "@/components/ui/input";
import { CreateStockCountSection } from "./CreateStockCountSection";
import { Link } from "react-router";
import { useInventoryRealtime } from "../inventory/useInventoryRealtime";

const pageSize = 20;

export function StockCountsPage() {
  const { can } = usePermissions();

  return (
    <div className="space-y-6">
      <PageHeader
        title="Stock counts"
        description="Review physical observations and approved inventory adjustments."
      />

      {can("StockCounts.Manage") && <CreateStockCountSection />}

      {can("StockCounts.Read") ? (
        <StockCountList />
      ) : (
        <FeedbackPanel title="Access restricted">
          <p>You do not have permission to view stock counts.</p>
        </FeedbackPanel>
      )}
    </div>
  );
}

function StockCountList() {
  useInventoryRealtime();

  const [pageNumber, setPageNumber] = useState(1);
  const [status, setStatus] = useState<StockCountStatus>();
  const [warehouseId, setWarehouseId] = useState("");
  const [searchInput, setSearchInput] = useState("");
  const [search, setSearch] = useState("");

  const warehouses = useWarehouses();

  const query = useStockCounts({
    pageNumber,
    pageSize,
    status,
    warehouseId: warehouseId || undefined,
    search: search || undefined,
  });

  const hasFilters =
    status !== undefined || warehouseId !== "" || search !== "";

  const totalPages = Math.max(
    1,
    Math.ceil((query.data?.totalCount ?? 0) / pageSize),
  );

  return (
    <div className="space-y-6">
      <section aria-label="Stock count filters" className="space-y-3">
        <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-[10rem_14rem_minmax(0,22rem)] xl:items-end">
          <div className="space-y-2">
            <Label htmlFor="stock-count-status">Status</Label>
            <select
              id="stock-count-status"
              value={status ?? ""}
              className="h-11 w-full rounded-lg border border-input bg-card px-3 text-sm focus-visible:outline-2 focus-visible:outline-offset-2"
              onChange={(event) => {
                const value = event.currentTarget.value;
                setStatus(
                  value === ""
                    ? undefined
                    : (Number(value) as StockCountStatus),
                );
                setPageNumber(1);
              }}
            >
              <option value="">All statuses</option>
              {Object.entries(stockCountStatusLabels).map(([value, label]) => (
                <option key={value} value={value}>
                  {label}
                </option>
              ))}
            </select>
          </div>

          <div className="space-y-2">
            <Label htmlFor="stock-count-warehouse">Warehouse</Label>
            <select
              id="stock-count-warehouse"
              value={warehouseId}
              disabled={warehouses.isPending || warehouses.isError}
              className="h-11 w-full rounded-lg border border-input bg-card px-3 text-sm focus-visible:outline-2 focus-visible:outline-offset-2 disabled:opacity-50"
              onChange={(event) => {
                setWarehouseId(event.currentTarget.value);
                setPageNumber(1);
              }}
            >
              <option value="">
                {warehouses.isPending
                  ? "Loading warehouses…"
                  : "All warehouses"}
              </option>
              {warehouses.data?.map((warehouse) => (
                <option key={warehouse.id} value={warehouse.id}>
                  {warehouse.code} — {warehouse.name}
                  {!warehouse.isActive ? " (inactive)" : ""}
                </option>
              ))}
            </select>
          </div>

          <form
            role="search"
            aria-label="Search stock counts"
            className="min-w-0 space-y-2 sm:col-span-2 xl:col-span-1"
            onSubmit={(event) => {
              event.preventDefault();
              setSearch(searchInput.trim());
              setPageNumber(1);
            }}
          >
            <Label htmlFor="stock-count-search">Reference or warehouse</Label>
            <div className="flex flex-col gap-2 sm:flex-row">
              <Input
                id="stock-count-search"
                type="search"
                value={searchInput}
                onChange={(event) => setSearchInput(event.currentTarget.value)}
                className="h-11 min-w-0"
              />
              <Button type="submit" className="min-h-11">
                Search
              </Button>
            </div>
          </form>
        </div>

        {warehouses.isError && (
          <div role="alert" className="space-y-2 text-sm text-destructive">
            <p>Couldn't load the warehouse filter.</p>
            <Button
              type="button"
              variant="outline"
              disabled={warehouses.isFetching}
              onClick={() => void warehouses.refetch()}
            >
              Retry warehouses
            </Button>
          </div>
        )}

        {hasFilters && (
          <Button
            type="button"
            variant="outline"
            onClick={() => {
              setStatus(undefined);
              setWarehouseId("");
              setSearchInput("");
              setSearch("");
              setPageNumber(1);
            }}
          >
            Clear filters
          </Button>
        )}
      </section>

      {query.isPending ? (
        <FeedbackPanel title="Loading stock counts" role="status">
          <p>Fetching counting sessions…</p>
        </FeedbackPanel>
      ) : query.isError ? (
        <FeedbackPanel title="Couldn't load stock counts" role="alert">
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
      ) : query.data.items.length === 0 ? (
        <FeedbackPanel
          title={
            query.data.totalCount > 0
              ? "No stock counts on this page"
              : hasFilters
                ? "No matching stock counts"
                : "No stock counts yet"
          }
        >
          <p>
            {query.data.totalCount > 0
              ? "Return to a previous page to view counting sessions."
              : hasFilters
                ? "Try another status, warehouse, or search term."
                : "No physical counting sessions have been recorded."}
          </p>
        </FeedbackPanel>
      ) : (
        <section aria-label="Stock count results" className="space-y-4">
          <p role="status" className="text-sm text-muted-foreground">
            Showing {query.data.items.length} of {query.data.totalCount} stock
            counts.
          </p>

          <ul className="divide-y rounded-xl border bg-card shadow-sm">
            {query.data.items.map((count) => (
              <li key={count.id} className="space-y-3 p-6">
                <div className="flex flex-wrap items-start justify-between gap-3">
                  <Link
                    to={`/stock-counts/${count.id}`}
                    className="rounded-sm underline-offset-4 hover:underline focus-visible:outline-2 focus-visible:outline-offset-4"
                  >
                    {count.reference}
                  </Link>
                  <span className="rounded-full bg-muted px-3 py-1 text-xs font-medium">
                    {stockCountStatusLabels[count.status]}
                  </span>
                </div>

                <div className="flex flex-wrap justify-between gap-3 text-sm text-muted-foreground">
                  <p className="wrap-break-word">
                    {count.warehouseName} · {count.warehouseCode}
                  </p>
                  <p className="tabular-nums">{count.lineCount} observations</p>
                </div>

                <p className="text-xs text-muted-foreground">
                  Created {new Date(count.createdAt).toLocaleString()}
                </p>
              </li>
            ))}
          </ul>
        </section>
      )}

      <nav
        aria-label="Stock count pagination"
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
          Page {pageNumber}
          {query.isSuccess && ` of ${totalPages}`}
        </p>

        <Button
          type="button"
          variant="outline"
          className="min-h-11"
          disabled={
            !query.isSuccess || pageNumber >= totalPages || query.isFetching
          }
          onClick={() => setPageNumber((page) => page + 1)}
        >
          Next
        </Button>
      </nav>
    </div>
  );
}
