<script setup lang="ts">
import { computed, ref, watch } from "vue";
import PageHeader from "@/components/PageHeader.vue";
import FeedbackPanel from "@/components/FeedbackPanel.vue";
import type { StockReservationStatus } from "@/types/api.ts";
import type { GetStockReservationParameters } from "./api.ts";
import { useInventoryRealtime } from "@/features/inventory/useInventoryRealtime";
import { useStockReservations } from "./useStockReservations.ts";
import { reservationStatusLabels } from "./stockReservationStatus.ts";
import { usePermissions } from "../auth/usePermissions.ts";
import CreateStockReservationSection from "./CreateStockReservationSection.vue";

useInventoryRealtime();

const { can } = usePermissions();

const searchInput = ref("");
const search = ref("");
const status = ref<StockReservationStatus | "">("");
const pageNumber = ref(1);
const pageSize = 20;

const statusOptions: StockReservationStatus[] = [1, 2, 3];

const parameters = computed<GetStockReservationParameters>(() => ({
  pageNumber: pageNumber.value,
  pageSize,
  search: search.value || undefined,
  status: status.value === "" ? undefined : status.value,
}));

const { data, isPending, isError, isSuccess, isFetching, error, refetch } =
  useStockReservations(parameters);

const totalPages = computed(() =>
  Math.max(
    1,
    Math.ceil(
      (data.value?.totalCount ?? 0) / (data.value?.pageSize ?? pageSize),
    ),
  ),
);

const emptyTitle = computed(() => {
  if ((data.value?.totalCount ?? 0) > 0) return "No reservations on this page";
  if (search.value || status.value !== "") return "No matching reservations";
  return "No reservations yet";
});

const emptyMessage = computed(() => {
  if ((data.value?.totalCount ?? 0) > 0) {
    return "Return to a previous page to view reservations.";
  }

  return search.value || status.value !== ""
    ? "Try another search or status."
    : "No stock reservations have been recorded.";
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

const inputClass =
  "min-h-11 w-full min-w-0 rounded-lg border border-border bg-card px-3 text-sm " +
  "focus-visible:outline-2 focus-visible:outline-primary";
</script>

<template>
  <div class="space-y-6">
    <PageHeader
      title="Stock reservations"
      description="Review allocated stock and reservation history."
    />

    <CreateStockReservationSection v-if="can('StockReservations.Manage')" />

    <div class="grid gap-4 sm:grid-cols-[minmax(0,22rem)_12rem] sm:items-end">
      <form
        role="search"
        aria-label="Search stock reservations"
        class="min-w-0 space-y-2"
        @submit.prevent="applySearch"
      >
        <label for="reservation-search" class="block text-sm font-medium">
          Reference, product, or warehouse
        </label>

        <div class="flex flex-col gap-2 sm:flex-row">
          <input
            id="reservation-search"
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
        <label for="reservation-status" class="block text-sm font-medium">
          Status
        </label>

        <select id="reservation-status" v-model="status" :class="inputClass">
          <option value="">All statuses</option>
          <option v-for="value in statusOptions" :key="value" :value="value">
            {{ reservationStatusLabels[value] }}
          </option>
        </select>
      </div>
    </div>

    <FeedbackPanel v-if="isPending" title="Loading reservations" role="status">
      <p>Fetching page {{ pageNumber }}.</p>
    </FeedbackPanel>

    <FeedbackPanel
      v-else-if="isError"
      title="Couldn't load reservations"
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

      <section v-else aria-label="Reservation results" class="space-y-4">
        <p role="status" class="text-sm text-muted-foreground">
          Showing {{ data.items.length }} of {{ data.totalCount }} reservations.
        </p>

        <ul
          class="divide-y divide-border rounded-xl border border-border bg-card shadow-sm"
        >
          <li
            v-for="reservation in data.items"
            :key="reservation.reservationId"
            class="space-y-3 p-6"
          >
            <div class="flex flex-wrap items-start justify-between gap-3">
              <RouterLink
                :to="{
                  name: 'stock-reservation-details',
                  params: { id: reservation.reservationId },
                }"
                class="rounded-sm underline underline-offset-4 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary"
              >
                {{ reservation.reference }}
              </RouterLink>

              <span class="rounded-full bg-muted px-3 py-1 text-xs font-medium">
                {{ reservationStatusLabels[reservation.status] }}
              </span>
            </div>

            <p class="text-sm wrap-break-word">
              {{ reservation.productName }} · {{ reservation.sku }}
            </p>

            <div
              class="flex flex-wrap justify-between gap-3 text-sm text-muted-foreground"
            >
              <p>
                {{ reservation.warehouseName }} ·
                {{ reservation.warehouseCode }}
              </p>

              <p class="font-medium tabular-nums">
                Reservation quantity: {{ reservation.quantity }}
              </p>
            </div>
          </li>
        </ul>
      </section>
    </template>

    <nav
      v-if="isSuccess || pageNumber > 1"
      aria-label="Reservation pagination"
      class="flex flex-wrap items-center justify-between gap-3"
    >
      <p role="status" class="text-sm text-muted-foreground">
        Page {{ pageNumber }}
        <template v-if="data">
          of {{ totalPages }} · {{ data.totalCount }} total reservations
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
