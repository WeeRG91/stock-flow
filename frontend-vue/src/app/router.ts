import { createRouter, createWebHistory } from "vue-router";
import DashboardPage from "../features/dashboard/DashboardPage.vue";
import InventoryPage from "../features/inventory/InventoryPage.vue";
import ProductsPage from "../features/products/ProductsPage.vue";
import ProductDetailsPage from "../features/products/ProductDetailsPage.vue";
import PurchaseOrdersPage from "../features/purchase-orders/PurchaseOrdersPage.vue";
import PurchaseOrderDetailsPage from "../features/purchase-orders/PurchaseOrderDetailsPage.vue";
import PurchasingNotificationsPage from "../features/purchasing-notification/PurchasingNotificationsPage.vue";
import SuppliersPage from "../features/suppliers/SuppliersPage.vue";
import SupplierDetailsPage from "../features/suppliers/SupplierDetailsPage.vue";
import TransfersPage from "../features/transfers/TransfersPage.vue";
import TransferDetailsPage from "../features/transfers/TransferDetailsPage.vue";
import StockReservationsPage from "../features/stock-reservations/StockReservationsPage.vue";
import StockReservationDetailsPage from "../features/stock-reservations/StockReservationDetailsPage.vue";
import WarehousesPage from "../features/warehouses/WarehousesPage.vue";
import WarehouseDetailsPage from "../features/warehouses/WarehouseDetailsPage.vue";
import LoginPage from "../features/auth/LoginPage.vue";
import ProtectedLayout from "./ProtectedLayout.vue";
import NotFoundPage from "./NotFoundPage.vue";

export const router = createRouter({
  history: createWebHistory(),
  routes: [
    {
      path: "/login",
      name: "login",
      component: LoginPage,
    },
    {
      path: "/",
      component: ProtectedLayout,
      meta: { requiresAuth: true },
      children: [
    {
      path: "",
      name: "dashboard",
      component: DashboardPage,
    },
    {
      path: "/inventory",
      name: "inventory",
      component: InventoryPage,
    },
    {
      path: "/products",
      name: "products",
      component: ProductsPage,
    },
    {
      path: "/products/:id",
      name: "product-details",
      component: ProductDetailsPage,
    },
    {
      path: "/purchase-orders",
      name: "purchase-orders",
      component: PurchaseOrdersPage,
    },
    {
      path: "/purchase-orders/:id",
      name: "purchase-order-details",
      component: PurchaseOrderDetailsPage,
    },
    {
      path: "/purchasing-notifications",
      name: "purchasing-notifications",
      component: PurchasingNotificationsPage,
    },
    {
      path: "/suppliers",
      name: "suppliers",
      component: SuppliersPage,
    },
    {
      path: "/suppliers/:id",
      name: "supplier-details",
      component: SupplierDetailsPage,
    },
    {
      path: "/transfers",
      name: "transfers",
      component: TransfersPage,
    },
    {
      path: "/transfers/:id",
      name: "transfer-details",
      component: TransferDetailsPage,
    },
    {
      path: "/warehouses",
      name: "warehouses",
      component: WarehousesPage,
    },
    {
      path: "/stock-reservations",
      name: "stock-reservations",
      component: StockReservationsPage,
    },
    {
      path: "/stock-reservations/:id",
      name: "stock-reservation-details",
      component: StockReservationDetailsPage,
    },
    {
      path: "/warehouses/:id",
      name: "warehouse-details",
      component: WarehouseDetailsPage,
    },
    {
      path: ":pathMatch(.*)*",
      name: "not-found",
      component: NotFoundPage,
    },
      ],
    },
  ],
});
