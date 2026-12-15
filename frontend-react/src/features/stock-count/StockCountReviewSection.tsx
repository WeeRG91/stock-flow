import { usePermissions } from "@/features/auth/usePermissions";
import type { StockCountDetailsDto } from "@/types/api";
import { StockCountReviewForm } from "./StockCountReviewForm";

export function StockCountReviewSection({
  count,
}: {
  count: StockCountDetailsDto;
}) {
  const { can, user } = usePermissions();

  if (count.status !== 2 || !can("StockCounts.Review")) {
    return null;
  }

  const userId = user.id.toLowerCase();

  const participated =
    count.submittedByUserId?.toLowerCase() === userId ||
    count.lines.some((line) => line.countedByUserId.toLowerCase() === userId);

  return (
    <section
      aria-labelledby="stock-count-review-heading"
      className="space-y-3 border-t pt-6"
    >
      <h3 id="stock-count-review-heading" className="font-semibold">
        Review stock count
      </h3>

      {participated ? (
        <p className="text-sm text-muted-foreground">
          Another authorized employee must review this count because you
          submitted it or recorded a physical observation.
        </p>
      ) : (
        <div className="space-y-4">
          <p className="text-sm text-muted-foreground">
            Approval does not change inventory. Adjustments are applied
            separately afterward.
          </p>

          <StockCountReviewForm count={count} />
        </div>
      )}
    </section>
  );
}
