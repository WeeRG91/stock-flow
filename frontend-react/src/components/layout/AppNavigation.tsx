import {
  ArrowLeftRight,
  Bell,
  Boxes,
  ClipboardList,
  LayoutDashboard,
  Package,
  Truck,
  Warehouse,
  History,
} from "lucide-react";
import { NavLink } from "react-router";

const navigationItems = [
  { to: "/", label: "Dashboard", icon: LayoutDashboard },
  { to: "/inventory", label: "Inventory", icon: Boxes },
  { to: "/products", label: "Products", icon: Package },
  { to: "/purchase-orders", label: "Purchase Orders", icon: ClipboardList },
  {
    to: "/purchasing-notifications",
    label: "Purchasing notifications",
    icon: Bell,
  },
  {
    to: "/stock-counts",
    label: "Stock counts",
    icon: ClipboardList,
  },
  {
    to: "/stock-reservations",
    label: "Stock reservations",
    icon: ClipboardList,
  },
  { to: "/suppliers", label: "Suppliers", icon: Truck },
  { to: "/warehouses", label: "Warehouses", icon: Warehouse },
  { to: "/transfers", label: "Warehouse transfers", icon: ArrowLeftRight },
  {
    to: "/warehouse-audit",
    label: "Warehouse audit",
    icon: History,
  },
];

export function AppNavigation({
  canReadPurchaseOrders,
  canReadTransfers,
  canReadStockReservations,
  canReadStockCounts,
  canReadWarehouseAudit,
  unreadPurchasingCount,
  onNavigate,
}: {
  canReadPurchaseOrders: boolean;
  canReadTransfers: boolean;
  canReadStockReservations: boolean;
  canReadStockCounts: boolean;
  canReadWarehouseAudit: boolean;
  unreadPurchasingCount: number;
  onNavigate?: () => void;
}) {
  const visibleItems = navigationItems.filter(({ to }) => {
    if (to === "/purchase-orders" || to === "/purchasing-notifications") {
      return canReadPurchaseOrders;
    }

    if (to === "/transfers") {
      return canReadTransfers;
    }

    if (to === "/stock-reservations") {
      return canReadStockReservations;
    }

    if (to === "/stock-counts") {
      return canReadStockCounts;
    }

    if (to === "/warehouse-audit") {
      return canReadWarehouseAudit;
    }

    return true;
  });

  return (
    <nav aria-label="Main navigation">
      <p className="mb-3 px-3 text-xs font-semibold tracking-wide text-muted-foreground">
        Workspace
      </p>

      <ul className="space-y-1.5">
        {visibleItems.map(({ to, label, icon: Icon }) => (
          <li key={to}>
            <NavLink
              to={to}
              end={to === "/"}
              onClick={onNavigate}
              className={({ isActive }) =>
                [
                  "flex min-h-11 items-center gap-3 rounded-xl px-3 py-2.5 text-sm",
                  "transition-colors duration-150 motion-reduce:transition-none",
                  "focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring",
                  isActive
                    ? "bg-sidebar-accent font-semibold text-sidebar-accent-foreground"
                    : "font-medium text-muted-foreground hover:bg-muted hover:text-sidebar-foreground",
                ].join(" ")
              }
            >
              <Icon
                aria-hidden="true"
                className="size-5 shrink-0"
                strokeWidth={1.75}
              />

              <span>{label}</span>
              {to === "/purchasing-notifications" &&
                unreadPurchasingCount > 0 && (
                  <>
                    <span
                      aria-hidden="true"
                      className="ml-auto shrink-0 rounded-full bg-primary px-2 py-0.5 text-xs font-semibold text-primary-foreground"
                    >
                      {unreadPurchasingCount > 99
                        ? "99+"
                        : unreadPurchasingCount}
                    </span>
                    <span className="sr-only">
                      , {unreadPurchasingCount} unread
                    </span>
                  </>
                )}
            </NavLink>
          </li>
        ))}
      </ul>
    </nav>
  );
}
