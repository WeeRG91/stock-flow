<script setup lang="ts">
import { computed, ref, watch } from "vue";
import PageHeader from "@/components/PageHeader.vue";
import FeedbackPanel from "@/components/FeedbackPanel.vue";
import type { PurchaseOrderStatus } from "@/types/api";
import type { GetPurchaseOrdersParameters } from "./api";
import { statusLabels } from "./purchaseOrderStatus";
import { usePurchaseOrders } from "./usePurchaseOrders";
import { usePermissions } from "../auth/usePermissions";
import CreatePurchaseOrderSection from "./CreatePurchaseOrderSection.vue";

const { can } = usePermissions();

const searchInput = ref("");
const search = ref("");
const status = ref<PurchaseOrderStatus | "">("");
const pageNumber = ref(1);
const pageSize = 20;

const statusOptions: PurchaseOrderStatus[] = [1, 2, 3, 4, 5, 6];

const parameters = computed<GetPurchaseOrdersParameters>(() => ({
  pageNumber: pageNumber.value,
  pageSize,
  search: search.value || undefined,
  status: status.value === "" ? undefined : status.value,
}));

const { data, isPending, isError, isSuccess, isFetching, error, refetch } =
  usePurchaseOrders(parameters);

const totalPages = computed(() =>
  Math.max(
    1,
    Math.ceil(
      (data.value?.totalCount ?? 0) / (data.value?.pageSize ?? pageSize),
    ),
  ),
);

const emptyTitle = computed(() => {
  if ((data.value?.totalCount ?? 0) > 0) return "No orders on this page";
  if (search.value || status.value !== "")
    return "No orders match your filters";
  return "No purchase orders yet";
});

const emptyMessage = computed(() => {
  if ((data.value?.totalCount ?? 0) > 0) {
    return "Go to a previous page to see the available orders.";
  }

  return search.value || status.value !== ""
    ? "Try another search or status."
    : "New purchase orders will appear here.";
});

watch(
  status,
  () => {
    pageNumber.value = 1;
  },
  { flush: "sync" },
);

function applySearch() {
  pageNumber.value = 1;
  search.value = searchInput.value.trim();
}

const dateFormat = new Intl.DateTimeFormat(undefined, {
  dateStyle: "medium",
});

function formatDate(value: string) {
  return dateFormat.format(new Date(value));
}

const inputClass =
  "min-h-11 w-full min-w-0 rounded-lg border border-border bg-card px-3 text-sm " +
  "focus-visible:outline-2 focus-visible:outline-primary";
</script>

<template>
  <div class="space-y-6">
    <PageHeader
      title="Purchase Orders"
      description="Review NovaTrade’s purchase orders."
    />

    <CreatePurchaseOrderSection v-if="can('PurchaseOrders.Manage')" />

    <div class="grid gap-4 sm:grid-cols-[minmax(0,22rem)_12rem] sm:items-end">
      <form
        role="search"
        aria-label="Search purchase orders"
        class="min-w-0 space-y-2"
        @submit.prevent="applySearch"
      >
        <label for="purchase-order-search" class="block text-sm font-medium">
          Order number, supplier code, or supplier name
        </label>

        <div class="flex flex-col gap-2 sm:flex-row">
          <input
            id="purchase-order-search"
            v-model="searchInput"
            type="search"
            :class="inputClass"
          />

          <button
            type="submit"
            class="min-h-11 rounded-lg bg-primary px-4 font-semibold text-primary-foreground"
          >
            Search
          </button>
        </div>
      </form>

      <div class="space-y-2">
        <label for="purchase-order-status" class="block text-sm font-medium">
          Status
        </label>

        <select id="purchase-order-status" v-model="status" :class="inputClass">
          <option value="">All statuses</option>
          <option v-for="value in statusOptions" :key="value" :value="value">
            {{ statusLabels[value] }}
          </option>
        </select>
      </div>
    </div>

    <FeedbackPanel
      v-if="isPending"
      title="Loading purchase orders"
      role="status"
    >
      <p>Fetching page {{ pageNumber }}.</p>
    </FeedbackPanel>

    <FeedbackPanel
      v-else-if="isError"
      title="Couldn't load purchase orders"
      role="alert"
    >
      <p>{{ error?.message ?? "Check your connection and try again." }}</p>

      <button
        type="button"
        :disabled="isFetching"
        class="min-h-11 rounded-lg border border-border px-4 text-foreground disabled:opacity-60"
        @click="refetch()"
      >
        {{ isFetching ? "Retrying…" : "Try again" }}
      </button>
    </FeedbackPanel>

    <template v-else-if="data">
      <FeedbackPanel v-if="data.items.length === 0" :title="emptyTitle">
        <p>{{ emptyMessage }}</p>
      </FeedbackPanel>

      <ul
        v-else
        aria-label="Purchase orders"
        class="divide-y divide-border rounded-xl border border-border bg-card"
      >
        <li
          v-for="order in data.items"
          :key="order.id"
          class="flex flex-wrap items-start justify-between gap-3 px-6 py-4"
        >
          <div class="min-w-0 space-y-1">
            <p class="font-medium wrap-break-word">
              <RouterLink
                :to="{
                  name: 'purchase-order-details',
                  params: { id: order.id },
                }"
                class="inline-flex min-h-11 items-center rounded-sm font-medium underline underline-offset-4 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary"
              >
                {{ order.orderNumber }}
              </RouterLink>
            </p>

            <p class="text-sm text-muted-foreground">
              {{ order.supplierName }} · {{ order.warehouseName }}
            </p>

            <p class="text-sm text-muted-foreground">
              <time :datetime="order.createdAt">
                {{ formatDate(order.createdAt) }}
              </time>
              · {{ order.lineCount }}
              {{ order.lineCount === 1 ? "line" : "lines" }}
            </p>
          </div>

          <span class="rounded-full bg-muted px-3 py-1 text-sm font-medium">
            {{ statusLabels[order.status] }}
          </span>
        </li>
      </ul>
    </template>

    <nav
      v-if="isSuccess || pageNumber > 1"
      aria-label="Purchase order pagination"
      class="flex flex-wrap items-center justify-between gap-3"
    >
      <p role="status" class="text-sm text-muted-foreground">
        Page {{ pageNumber }}
        <template v-if="data">
          of {{ totalPages }} · {{ data.totalCount }} total orders
        </template>
      </p>

      <div class="flex gap-2">
        <button
          type="button"
          :disabled="pageNumber <= 1 || isFetching"
          class="min-h-11 rounded-lg border border-border bg-card px-4 disabled:opacity-60"
          @click="pageNumber--"
        >
          Previous
        </button>

        <button
          type="button"
          :disabled="!isSuccess || pageNumber >= totalPages || isFetching"
          class="min-h-11 rounded-lg border border-border bg-card px-4 disabled:opacity-60"
          @click="pageNumber++"
        >
          Next
        </button>
      </div>
    </nav>
  </div>
</template>
