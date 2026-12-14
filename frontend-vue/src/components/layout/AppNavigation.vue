<script setup lang="ts">
import { usePermissions } from "@/features/auth/usePermissions";
import { usePurchasingNotifications } from "@/features/purchasing-notification/usePurchasingNotifications";
import {
  ArrowLeftRight,
  Bell,
  Boxes,
  ClipboardList,
  LayoutDashboard,
  Package,
  Truck,
  Warehouse,
} from "lucide-vue-next";
import { computed } from "vue";
import { RouterLink, useRoute } from "vue-router";

const emit = defineEmits<{
  navigate: [];
}>();

const route = useRoute();
const { can, user } = usePermissions();

const inboxUserId = computed(() =>
  can("PurchaseOrders.Read") ? (user.value?.id ?? "") : "",
);

const { data: inbox } = usePurchasingNotifications(inboxUserId);

const unreadCount = computed(() => inbox.value?.unreadCount ?? 0);

function isActive(path: string) {
  if (path === "/") {
    return route.path === "/";
  }

  return route.path === path || route.path.startsWith(`${path}/`);
}

const navigationItems = [
  { to: "/", label: "Dashboard", icon: LayoutDashboard },
  { to: "/inventory", label: "Inventory", icon: Boxes },
  { to: "/products", label: "Products", icon: Package },
  {
    to: "/purchase-orders",
    label: "Purchase Orders",
    icon: ClipboardList,
  },
  {
    to: "/purchasing-notifications",
    label: "Purchasing notifications",
    icon: Bell,
  },
  {
    to: "/stock-reservations",
    label: "Stock reservations",
    icon: ClipboardList,
  },
  { to: "/suppliers", label: "Suppliers", icon: Truck },
  { to: "/warehouses", label: "Warehouses", icon: Warehouse },
  {
    to: "/transfers",
    label: "Warehouse transfers",
    icon: ArrowLeftRight,
  },
];

const visibleItems = computed(() =>
  navigationItems.filter((item) => {
    if (
      item.to === "/purchase-orders" ||
      item.to === "/purchasing-notifications"
    ) {
      return can("PurchaseOrders.Read");
    }

    if (item.to === "/transfers") {
      return can("Transfers.Read");
    }

    if (item.to === "/stock-reservations") {
      return can("Inventory.Read");
    }

    return true;
  }),
);
</script>

<template>
  <nav aria-label="Main navigation">
    <p class="mb-3 px-3 text-xs font-semibold text-sidebar-foreground/60">
      Workspace
    </p>

    <ul class="space-y-1.5">
      <li v-for="item in visibleItems" :key="item.to">
        <RouterLink
          :to="item.to"
          @click="emit('navigate')"
          class="flex min-h-11 items-center rounded-xl gap-3 px-3 py-2.5 text-sm font-medium transition-colors hover:bg-sidebar-foreground/10 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary"
          :class="{
            'bg-sidebar-accent text-sidebar-accent-foreground': isActive(
              item.to,
            ),
          }"
        >
          <component
            :is="item.icon"
            class="size-5 shrink-0"
            :stroke-width="1.75"
            aria-hidden="true"
          />

          <span>{{ item.label }}</span>

          <template
            v-if="item.to === '/purchasing-notifications' && unreadCount > 0"
          >
            <span
              aria-hidden="true"
              class="ml-auto shrink-0 rounded-full bg-primary px-2 py-0.5 text-xs font-semibold text-primary-foreground"
            >
              {{ unreadCount > 99 ? "99+" : unreadCount }}
            </span>

            <span class="sr-only"> , {{ unreadCount }} unread </span>
          </template>
        </RouterLink>
      </li>
    </ul>
  </nav>
</template>
