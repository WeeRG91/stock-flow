import type { StockCountDetailsDto } from "@/types/api";

type HistoryEntry = {
  label: string;
  at: string | null;
  userId: string | null;
  reason?: string | null;
};

export function StockCountHistory({ count }: { count: StockCountDetailsDto }) {
  const entries: HistoryEntry[] = [
    {
      label: "Created",
      at: count.createdAt,
      userId: count.createdByUserId,
    },
    {
      label: "Submitted for review",
      at: count.submittedAt,
      userId: count.submittedByUserId,
    },
    {
      label: count.status === 4 ? "Rejected" : "Approved",
      at: count.reviewedAt,
      userId: count.reviewedByUserId,
      reason: count.reviewReason,
    },
    {
      label: "Applied to inventory",
      at: count.appliedAt,
      userId: count.appliedByUserId,
    },
  ];

  return (
    <section
      aria-labelledby="stock-count-history-heading"
      className="space-y-4 border-t pt-6"
    >
      <h3 id="stock-count-history-heading" className="font-semibold">
        Counting session history
      </h3>

      <ol className="space-y-4">
        {entries.map((entry) => {
          if (!entry.at) return null;

          return (
            <li
              key={entry.label}
              className="space-y-2 border-l-2 border-primary/30 pl-4"
            >
              <p className="text-sm font-medium">{entry.label}</p>

              <p className="text-xs text-muted-foreground">
                <time dateTime={entry.at}>
                  {new Date(entry.at).toLocaleString()}
                </time>
              </p>

              {entry.userId && (
                <p className="text-xs text-muted-foreground wrap-break-word">
                  Employee ID: {entry.userId}
                </p>
              )}

              {entry.reason && (
                <p className="text-sm whitespace-pre-wrap wrap-break-word">
                  {entry.reason}
                </p>
              )}
            </li>
          );
        })}
      </ol>
    </section>
  );
}
