<script setup lang="ts">
import FeedbackPanel from '@/components/FeedbackPanel.vue'
import { useProducts } from '@/features/products/useProducts'
import { useWarehouses } from '@/features/warehouses/useWarehouses'
import ReceiveStockForm from './ReceiveStockForm.vue'

const {
  data: products,
  isPending: productsPending,
  isError: productsFailed,
  isFetching: productsFetching,
  refetch: refetchProducts,
} = useProducts()

const {
  data: warehouses,
  isPending: warehousesPending,
  isError: warehousesFailed,
  isFetching: warehousesFetching,
  refetch: refetchWarehouses,
} = useWarehouses()

function retryOptions() {
  void refetchProducts()
  void refetchWarehouses()
}
</script>

<template>
  <FeedbackPanel
    v-if="productsPending || warehousesPending"
    title="Preparing stock receipt"
    role="status"
  >
    <p>Loading products and warehouse options…</p>
  </FeedbackPanel>

  <FeedbackPanel
    v-else-if="productsFailed || warehousesFailed"
    title="Stock receipt unavailable"
    role="alert"
  >
    <p>Couldn't load products or warehouses for stock receipt.</p>

    <button
      type="button"
      :disabled="productsFetching || warehousesFetching"
      class="min-h-11 rounded-lg border border-border px-4 text-foreground disabled:opacity-60"
      @click="retryOptions"
    >
      Retry loading options
    </button>
  </FeedbackPanel>

  <template v-else-if="products && warehouses">
    <FeedbackPanel
      v-if="!products.some(product => product.isActive) ||
            !warehouses.some(warehouse => warehouse.isActive)"
      title="Stock receipt needs active catalog entries"
    >
      <p>
        Stock receipt requires at least one active product and one active warehouse.
      </p>
    </FeedbackPanel>

    <ReceiveStockForm
      v-else
      :products="products"
      :warehouses="warehouses"
    />
  </template>
</template>