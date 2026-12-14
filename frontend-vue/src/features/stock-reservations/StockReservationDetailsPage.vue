<script setup lang="ts">
import { computed } from "vue";
import { RouterLink, useRoute } from "vue-router";
import PageHeader from "@/components/PageHeader.vue";
import FeedbackPanel from "@/components/FeedbackPanel.vue";
import { ApiError } from "@/lib/ApiError";
import { useInventoryRealtime } from "@/features/inventory/useInventoryRealtime";
import { useStockReservation } from "./useStockReservation";
import { reservationStatusLabels } from "./stockReservationStatus";
import StockReservationHistory from "./StockReservationHistory.vue";
import StockReservationActions from "./StockReservationActions.vue";
import { usePermissions } from "../auth/usePermissions.ts";

const route = useRoute();
const { can } = usePermissions();

const reservationId = computed(() => {
  const id = route.params.id;
  return typeof id === "string" ? id : "";
});

const {
  data: reservation,
  isPending,
  isError,
  isFetching,
  error,
  refetch,
} = useStockReservation(reservationId);

const isNotFound = computed(
  () => error.value instanceof ApiError && error.value.status === 404,
);

useInventoryRealtime();
</script>

<template>
  <div class="space-y-6">
    <PageHeader
      title="Reservation details"
      description="Review the stock allocation and its lifecycle."
    />

    <RouterLink
      to="/stock-reservations"
      class="inline-flex min-h-11 items-center rounded-sm underline underline-offset-4"
    >
      Back to reservations
    </RouterLink>

    <FeedbackPanel
      v-if="!reservationId"
      title="Missing reservation identifier"
      role="alert"
    >
      <p>A reservation identifier is required.</p>
    </FeedbackPanel>

    <FeedbackPanel
      v-else-if="isPending"
      title="Loading reservation"
      role="status"
    >
      <p>Fetching reservation details…</p>
    </FeedbackPanel>

    <FeedbackPanel
      v-else-if="isError"
      :title="
        isNotFound ? 'Reservation not found' : `Couldn't load reservation`
      "
      role="alert"
    >
      <p>
        {{
          isNotFound
            ? "Return to the reservation list to select another."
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

    <section
      v-else-if="reservation"
      aria-labelledby="reservation-heading"
      class="space-y-6 rounded-xl border border-border bg-card p-6 shadow-sm"
    >
      <div class="flex flex-wrap items-start justify-between gap-3">
        <h2
          id="reservation-heading"
          class="min-w-0 text-lg font-semibold wrap-break-word"
        >
          {{ reservation.reference }}
        </h2>

        <span class="rounded-full bg-muted px-3 py-1 text-xs font-medium">
          {{ reservationStatusLabels[reservation.status] }}
        </span>
      </div>

      <dl class="grid gap-6 sm:grid-cols-2">
        <div>
          <dt class="text-xs text-muted-foreground">Product</dt>
          <dd class="mt-1 text-sm wrap-break-word">
            <RouterLink
              :to="{
                name: 'product-details',
                params: { id: reservation.productId },
              }"
              class="rounded-sm underline underline-offset-4"
            >
              {{ reservation.productName }}
            </RouterLink>
            <p class="mt-1 font-mono text-xs text-muted-foreground">
              {{ reservation.sku }}
            </p>
          </dd>
        </div>

        <div>
          <dt class="text-xs text-muted-foreground">Warehouse</dt>
          <dd class="mt-1 text-sm wrap-break-word">
            <RouterLink
              :to="{
                name: 'warehouse-details',
                params: { id: reservation.warehouseId },
              }"
              class="rounded-sm underline underline-offset-4"
            >
              {{ reservation.warehouseName }}
            </RouterLink>
            <p class="mt-1 font-mono text-xs text-muted-foreground">
              {{ reservation.warehouseCode }}
            </p>
          </dd>
        </div>

        <div>
          <dt class="text-xs text-muted-foreground">Reservation quantity</dt>
          <dd class="mt-1 font-semibold tabular-nums">
            {{ reservation.quantity }}
          </dd>
        </div>
      </dl>

      <StockReservationActions
        v-if="
          can('StockReservations.Manage') || can('StockReservations.Fulfill')
        "
        :key="reservation.reservationId"
        :reservation="reservation"
        :refreshing="isFetching"
        :can-release="can('StockReservations.Manage')"
        :can-fulfill="can('StockReservations.Fulfill')"
        @refresh="refetch()"
      />

      <StockReservationHistory :reservation="reservation" />
    </section>
  </div>
</template>
