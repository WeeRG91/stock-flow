import { useId, useState } from "react";
import { Button } from "@/components/ui/button";

export type AuditDateRange = {
  from?: string;
  to?: string;
};

type Props = {
  fromDate: string;
  toDate: string;
  onFromChange: (value: string) => void;
  onToChange: (value: string) => void;
  onApply: (range: AuditDateRange) => void;
};

function toUtcBoundary(value: string, nextDay: boolean): string {
  const date = new Date(`${value}T00:00:00`);

  if (nextDay) {
    date.setDate(date.getDate() + 1);
  }

  if (!Number.isFinite(date.getTime()) || date.getFullYear() > 9999) {
    throw new Error("Select dates within the supported range.");
  }

  return date.toISOString();
}

export function AuditDateFilters({
  fromDate,
  toDate,
  onFromChange,
  onToChange,
  onApply,
}: Props) {
  const id = useId();
  const [error, setError] = useState<string | null>(null);

  function apply() {
    setError(null);

    if (fromDate && toDate && fromDate > toDate) {
      setError("The last day must be on or after the first day.");
      return;
    }

    try {
      onApply({
        from: fromDate ? toUtcBoundary(fromDate, false) : undefined,
        to: toDate ? toUtcBoundary(toDate, true) : undefined,
      });
    } catch (failure) {
      setError(
        failure instanceof Error ? failure.message : "Select valid dates.",
      );
    }
  }

  return (
    <form
      className="space-y-3 sm:col-span-2 xl:col-span-3"
      onSubmit={(event) => {
        event.preventDefault();
        apply();
      }}
    >
      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-[1fr_1fr_auto] xl:items-end">
        <div className="space-y-2">
          <label htmlFor={`${id}-from`} className="text-sm font-medium">
            First day
          </label>
          <input
            id={`${id}-from`}
            type="date"
            max="9999-12-31"
            value={fromDate}
            aria-describedby={`${id}-help`}
            className="min-h-11 w-full rounded-md border bg-background px-3 text-sm focus-visible:outline-2 focus-visible:outline-offset-2"
            onChange={(event) => {
              setError(null);
              onFromChange(event.target.value);
            }}
          />
        </div>

        <div className="space-y-2">
          <label htmlFor={`${id}-to`} className="text-sm font-medium">
            Last day
          </label>
          <input
            id={`${id}-to`}
            type="date"
            max="9999-12-31"
            value={toDate}
            aria-describedby={`${id}-help`}
            className="min-h-11 w-full rounded-md border bg-background px-3 text-sm focus-visible:outline-2 focus-visible:outline-offset-2"
            onChange={(event) => {
              setError(null);
              onToChange(event.target.value);
            }}
          />
        </div>

        <Button type="submit" variant="outline" className="min-h-11">
          Apply dates
        </Button>
      </div>

      <p id={`${id}-help`} className="text-xs text-muted-foreground">
        Both selected days are included, using your browser’s local time zone.
        Leave either date blank for an open-ended range. Changes take effect
        when you select Apply dates.
      </p>

      {error && (
        <p role="alert" className="text-sm text-destructive">
          {error}
        </p>
      )}
    </form>
  );
}
