<script setup lang="ts">
import { computed } from "vue";
import { RouterLink, useRoute } from "vue-router";
import PageHeader from "@/components/PageHeader.vue";
import FeedbackPanel from "@/components/FeedbackPanel.vue";
import { ApiError } from "@/lib/ApiError";
import { statusLabels } from "./purchaseOrderStatus";
import { usePurchaseOrder } from "./usePurchaseOrder";
import PurchaseOrderLines from "./PurchaseOrderLines.vue";
import { usePermissions } from "../auth/usePermissions.ts";
import DraftPurchaseOrderActions from "./DraftPurchaseOrderActions.vue";
import PurchaseOrderDecision from "./PurchaseOrderDecision.vue";
import ConfirmGoodsReceiptForm from "./ConfirmGoodsReceiptForm.vue";
import GoodsReceiptHistory from "./GoodsReceiptHistory.vue";

const route = useRoute();
const { can, user } = usePermissions();

const orderId = computed(() => {
  const id = route.params.id;
  return typeof id === "string" ? id : "";
});

const {
  data: order,
  isPending,
  isError,
  isFetching,
  error,
  refetch,
} = usePurchaseOrder(orderId);

const isNotFound = computed(
  () => error.value instanceof ApiError && error.value.status === 404,
);

const dateTimeFormat = new Intl.DateTimeFormat(undefined, {
  dateStyle: "medium",
  timeStyle: "short",
  timeZone: "Europe/Luxembourg",
});

function formatDateTime(value: string) {
  return dateTimeFormat.format(new Date(value));
}
</script>

<template>
  <div class="space-y-6">
    <PageHeader
      :title="order?.orderNumber ?? 'Purchase order details'"
      description="Review the supplier, warehouse, and status for this order."
    />

    <RouterLink
      to="/purchase-orders"
      class="inline-flex min-h-11 items-center rounded-lg text-sm font-medium underline underline-offset-4"
    >
      Back to purchase orders
    </RouterLink>

    <FeedbackPanel
      v-if="!orderId"
      title="Missing order identifier"
      role="alert"
    >
      <p>Open an order from the purchase orders list.</p>
    </FeedbackPanel>

    <FeedbackPanel
      v-else-if="isPending"
      title="Loading purchase order"
      role="status"
    >
      <p>Fetching order details.</p>
    </FeedbackPanel>

    <FeedbackPanel
      v-else-if="isError"
      :title="
        isNotFound ? 'Purchase order not found' : `Couldn't load purchase order`
      "
      role="alert"
    >
      <p>
        {{
          isNotFound
            ? "Choose another order from the list."
            : (error?.message ?? "Check your connection and try again.")
        }}
      </p>

      <button
        v-if="!isNotFound"
        type="button"
        :disabled="isFetching"
        class="min-h-11 rounded-lg border border-border px-4 text-foreground disabled:opacity-60"
        @click="refetch()"
      >
        {{ isFetching ? "Retrying…" : "Try again" }}
      </button>
    </FeedbackPanel>

    <template v-else-if="order">
      <dl
        class="grid gap-4 rounded-xl border border-border bg-card p-6 sm:grid-cols-2 xl:grid-cols-4"
      >
        <div>
          <dt class="text-sm text-muted-foreground">Supplier</dt>
          <dd class="font-medium">{{ order.supplierName }}</dd>
        </div>

        <div>
          <dt class="text-sm text-muted-foreground">Warehouse</dt>
          <dd class="font-medium">{{ order.warehouseName }}</dd>
        </div>

        <div>
          <dt class="text-sm text-muted-foreground">Status</dt>
          <dd class="font-medium">{{ statusLabels[order.status] }}</dd>
        </div>

        <div>
          <dt class="text-sm text-muted-foreground">Expected delivery</dt>
          <dd class="font-medium">
            <time
              v-if="order.expectedDeliveryDate"
              :datetime="order.expectedDeliveryDate"
            >
              {{ order.expectedDeliveryDate }}
            </time>
            <template v-else>Not set</template>
          </dd>
        </div>
      </dl>

      <FeedbackPanel v-if="order.overdueAlert" title="Overdue delivery history">
        <p
          class="font-semibold"
          :class="
            order.overdueAlert.resolvedAt ? 'text-green-800' : 'text-red-700'
          "
        >
          {{
            order.overdueAlert.resolvedAt
              ? "Resolved"
              : "Active · Delivery overdue"
          }}
        </p>

        <dl class="grid gap-3 sm:grid-cols-2">
          <div>
            <dt class="font-medium">Detected at</dt>
            <dd>
              <time :datetime="order.overdueAlert.detectedAt">
                {{ formatDateTime(order.overdueAlert.detectedAt) }}
              </time>
            </dd>
          </div>

          <div>
            <dt class="font-medium">Resolved at</dt>
            <dd>
              <time
                v-if="order.overdueAlert.resolvedAt"
                :datetime="order.overdueAlert.resolvedAt"
              >
                {{ formatDateTime(order.overdueAlert.resolvedAt) }}
              </time>
              <template v-else>Still active</template>
            </dd>
          </div>
        </dl>
      </FeedbackPanel>

      <PurchaseOrderLines :order="order" />

      <DraftPurchaseOrderActions
        v-if="order.status === 1 && can('PurchaseOrders.Manage')"
        :key="order.id"
        :order="order"
      />

      <PurchaseOrderDecision
        v-if="order.status === 2 && can('PurchaseOrders.Approve') && user"
        :key="order.id"
        :order="order"
        :is-creator="user.id === order.createdByUserId"
      />

      <GoodsReceiptHistory :key="order.id" :order="order" />

      <ConfirmGoodsReceiptForm
        v-if="can('Inventory.Receive') && [3, 5, 6].includes(order.status)"
        :key="order.id"
        :order="order"
      />
    </template>
  </div>
</template>
