import type { StockReservationStatus } from "@/types/api";

export const reservationStatusLabels: Record<StockReservationStatus, string> = {
  1: "Active",
  2: "Released",
  3: "Fulfilled",
};
