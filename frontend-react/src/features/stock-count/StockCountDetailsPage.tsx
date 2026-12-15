import { Link, useParams } from "react-router";
import { PageHeader } from "@/components/PageHeader";
import { FeedbackPanel } from "@/components/FeedbackPanel";
import { Button } from "@/components/ui/button";
import { usePermissions } from "@/features/auth/usePermissions";
import { ApiError } from "@/lib/ApiError";
import { useStockCount } from "./useStockCount";
import { stockCountStatusLabels } from "./stockCountStatus";
import { AddStockCountLineSection } from "./AddStockCountLineSection";
import { StockCountObservations } from "./StockCountObservations";
import { SubmitStockCountButton } from "./SubmitStockCountButton";
import { StockCountReviewSection } from "./StockCountReviewSection";
import { ApplyStockCountButton } from "./ApplyStockCountButton";
import { StockCountHistory } from "./StockCountHistory";
import { useInventoryRealtime } from "../inventory/useInventoryRealtime";

export function StockCountDetailsPage() {
  const { id } = useParams<{ id: string }>();
  const { can } = usePermissions();

  return (
    <div className="space-y-6">
      <PageHeader
        title="Stock count details"
        description="Review this counting session and its physical observations."
      />

      <Link
        to="/stock-counts"
        className="inline-flex min-h-11 items-center rounded-sm text-primary underline underline-offset-4 focus-visible:outline-2 focus-visible:outline-offset-4"
      >
        Back to stock counts
      </Link>

      {!can("StockCounts.Read") ? (
        <FeedbackPanel title="Access restricted">
          <p>You do not have permission to view stock counts.</p>
        </FeedbackPanel>
      ) : !id ? (
        <FeedbackPanel title="Missing stock count identifier" role="alert">
          <p>A stock count identifier is required.</p>
        </FeedbackPanel>
      ) : (
        <StockCountDetails stockCountId={id} />
      )}
    </div>
  );
}

function StockCountDetails({ stockCountId }: { stockCountId: string }) {
  useInventoryRealtime();

  const query = useStockCount(stockCountId);
  const { can } = usePermissions();

  if (query.isPending) {
    return (
      <FeedbackPanel title="Loading stock count" role="status">
        <p>Fetching counting session details…</p>
      </FeedbackPanel>
    );
  }

  if (query.isError) {
    const isNotFound =
      query.error instanceof ApiError && query.error.status === 404;

    return (
      <FeedbackPanel
        title={
          isNotFound ? "Stock count not found" : "Couldn't load stock count"
        }
        role="alert"
      >
        <p>
          {isNotFound
            ? "Return to the list to select another counting session."
            : query.error.message}
        </p>

        {!isNotFound && (
          <Button
            type="button"
            variant="outline"
            disabled={query.isFetching}
            onClick={() => void query.refetch()}
          >
            Try again
          </Button>
        )}
      </FeedbackPanel>
    );
  }

  const count = query.data;

  return (
    <section
      aria-labelledby="stock-count-heading"
      className="space-y-6 rounded-xl border bg-card p-6 shadow-sm"
    >
      <div className="flex flex-wrap items-start justify-between gap-3">
        <h2
          id="stock-count-heading"
          className="min-w-0 text-lg font-semibold wrap-break-word"
        >
          {count.reference}
        </h2>
        <span className="rounded-full bg-muted px-3 py-1 text-xs font-medium">
          {stockCountStatusLabels[count.status]}
        </span>
      </div>

      <dl className="grid gap-6 sm:grid-cols-2">
        <div>
          <dt className="text-xs text-muted-foreground">Warehouse</dt>
          <dd className="mt-1 text-sm wrap-break-word">
            {count.warehouseName} · {count.warehouseCode}
          </dd>
        </div>

        <div>
          <dt className="text-xs text-muted-foreground">Created</dt>
          <dd className="mt-1 text-sm">
            <time dateTime={count.createdAt}>
              {new Date(count.createdAt).toLocaleString()}
            </time>
          </dd>
        </div>
      </dl>

      {count.status === 1 && can("StockCounts.Manage") && (
        <AddStockCountLineSection count={count} />
      )}

      <StockCountObservations count={count} />

      {count.status === 1 && can("StockCounts.Submit") && (
        <SubmitStockCountButton count={count} />
      )}

      <StockCountReviewSection count={count} />

      {count.status === 3 && can("StockCounts.Apply") && (
        <ApplyStockCountButton count={count} />
      )}

      <StockCountHistory count={count} />
    </section>
  );
}
