import type { StockCountStatus } from "@/types/api";

export const stockCountStatusLabels: Record<StockCountStatus, string> = {
  1: "Draft",
  2: "Submitted",
  3: "Approved",
  4: "Rejected",
  5: "Applied",
};
