import { Route, Routes } from "react-router";
import { DashboardPage } from "../features/dashboard/DashboardPage";
import { InventoryPage } from "../features/inventory/InventoryPage";
import { ProductsPage } from "../features/products/ProductsPage";
import { WarehousesPage } from "../features/warehouses/WarehousesPage";
import { NotFoundPage } from "./NotFoundPage";
import { SuppliersPage } from "@/features/suppliers/SuppliersPage";
import { SupplierDetailsPage } from "@/features/suppliers/SupplierDetailsPage";
import { ProtectedLayout } from "./ProtectedLayout";
import { LoginPage } from "@/features/auth/LoginPage";
import { PurchaseOrdersPage } from "@/features/purchase-orders/PurchaseOrdersPage";
import { PurchaseOrderDetailsPage } from "@/features/purchase-orders/PurchaseOrderDetailsPage";
import { PurchasingNotificationsPage } from "@/features/purchasing-notification/PurchasingNotificationsPage";
import { TransfersPage } from "@/features/transfers/TransfersPage";
import { TransferDetailsPage } from "@/features/transfers/TransferDetailsPage";
import { ProductDetailsPage } from "@/features/products/ProductDetailsPage";
import { WarehouseDetailsPage } from "@/features/warehouses/WarehouseDetailsPage";
import { StockReservationsPage } from "@/features/stock-reservations/StockReservationsPage";
import { StockReservationDetailsPage } from "@/features/stock-reservations/StockReservationDetailsPage";
import { StockCountsPage } from "@/features/stock-count/StockCountsPage";
import { StockCountDetailsPage } from "@/features/stock-count/StockCountDetailsPage";
import { WarehouseAuditPage } from "@/features/warehouse-audit/WarehouseAuditPage";
import { InventoryReconciliationPage } from "@/features/warehouse-audit/InventoryReconciliationPage";
import { OutstandingTransfersPage } from "@/features/warehouse-audit/OutstandingTransfersPage";

export function AppRoutes() {
  return (
    <Routes>
      <Route path="/login" element={<LoginPage />} />

      <Route element={<ProtectedLayout />}>
        <Route path="/" element={<DashboardPage />} />
        <Route path="/inventory" element={<InventoryPage />} />
        <Route path="/products" element={<ProductsPage />} />
        <Route path="/products/:id" element={<ProductDetailsPage />} />
        <Route path="/warehouses" element={<WarehousesPage />} />
        <Route path="/warehouses/:id" element={<WarehouseDetailsPage />} />
        <Route path="/suppliers" element={<SuppliersPage />} />
        <Route path="/suppliers/:id" element={<SupplierDetailsPage />} />
        <Route path="/purchase-orders" element={<PurchaseOrdersPage />} />
        <Route
          path="/purchase-orders/:id"
          element={<PurchaseOrderDetailsPage />}
        />
        <Route
          path="/purchasing-notifications"
          element={<PurchasingNotificationsPage />}
        />
        <Route path="/transfers" element={<TransfersPage />} />
        <Route path="/transfers/:id" element={<TransferDetailsPage />} />
        <Route path="/stock-reservations" element={<StockReservationsPage />} />
        <Route
          path="/stock-reservations/:id"
          element={<StockReservationDetailsPage />}
        />
        <Route path="/stock-counts" element={<StockCountsPage />} />
        <Route path="/stock-counts/:id" element={<StockCountDetailsPage />} />
        <Route path="/warehouse-audit" element={<WarehouseAuditPage />} />
        <Route
          path="/warehouse-audit/reconciliation"
          element={<InventoryReconciliationPage />}
        />
        <Route
          path="/warehouse-audit/outstanding-transfers"
          element={<OutstandingTransfersPage />}
        />
        <Route path="*" element={<NotFoundPage />} />
      </Route>
    </Routes>
  );
}
