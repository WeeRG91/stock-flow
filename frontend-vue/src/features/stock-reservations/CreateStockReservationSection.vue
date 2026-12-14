<script setup lang="ts">
import FeedbackPanel from "@/components/FeedbackPanel.vue";
import { useProducts } from "@/features/products/useProducts";
import { useWarehouses } from "@/features/warehouses/useWarehouses";
import CreateStockReservationForm from "./CreateStockReservationForm.vue";

const {
  data: products,
  isPending: productsPending,
  isError: productsFailed,
  isFetching: productsFetching,
  refetch: refetchProducts,
} = useProducts();

const {
  data: warehouses,
  isPending: warehousesPending,
  isError: warehousesFailed,
  isFetching: warehousesFetching,
  refetch: refetchWarehouses,
} = useWarehouses();

function retryOptions() {
  void refetchProducts();
  void refetchWarehouses();
}
</script>

<template>
  <FeedbackPanel
    v-if="productsFailed || warehousesFailed"
    title="Reservation form unavailable"
    role="alert"
  >
    <p>Couldn't load products or warehouses.</p>

    <button
      type="button"
      :disabled="productsFetching || warehousesFetching"
      class="min-h-11 rounded-lg border border-border px-4 text-foreground disabled:opacity-60"
      @click="retryOptions"
    >
      Try again
    </button>
  </FeedbackPanel>

  <FeedbackPanel
    v-else-if="productsPending || warehousesPending"
    title="Preparing stock reservation"
    role="status"
  >
    <p>Loading products and warehouses…</p>
  </FeedbackPanel>

  <template v-else-if="products && warehouses">
    <FeedbackPanel
      v-if="
        !products.some((product) => product.isActive) ||
        !warehouses.some((warehouse) => warehouse.isActive)
      "
      title="Active catalog entries required"
    >
      <p>Reservations require an active product and an active warehouse.</p>
    </FeedbackPanel>

    <CreateStockReservationForm
      v-else
      :products="products"
      :warehouses="warehouses"
    />
  </template>
</template>
