import type { CurrentUserResponse } from "@/types/api";
import { useOutletContext } from "react-router";

type AuthenticatedOutletContext = {
  user: CurrentUserResponse;
};

type Capability =
  | "Catalog.Read"
  | "Inventory.Read"
  | "Inventory.Receive"
  | "Suppliers.Read"
  | "Suppliers.Manage"
  | "BackgroundJobs.Manage"
  | "PurchaseOrders.Read"
  | "PurchaseOrders.Manage"
  | "PurchaseOrders.Approve"
  | "Transfers.Read"
  | "Transfers.Manage"
  | "Transfers.Dispatch"
  | "Transfers.Receive"
  | "StockReservations.Manage"
  | "StockReservations.Fulfill"
  | "StockCounts.Read"
  | "StockCounts.Manage"
  | "StockCounts.Submit"
  | "StockCounts.Review"
  | "StockCounts.Apply";

export function usePermissions() {
  const { user } = useOutletContext<AuthenticatedOutletContext>();

  function can(capability: Capability): boolean {
    return user.capabilities.includes(capability);
  }

  return { can, user };
}
