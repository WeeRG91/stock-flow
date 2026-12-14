import { useCurrentUser } from "./useCurrentUser";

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
  | "StockReservations.Fulfill";

export function usePermissions() {
  const { data: user } = useCurrentUser();

  function can(capability: Capability): boolean {
    return user.value?.capabilities.includes(capability) ?? false;
  }

  return { can, user };
}
