<script setup lang="ts">
import { computed } from 'vue'
import FeedbackPanel from '@/components/FeedbackPanel.vue'
import { useSuppliers } from '@/features/suppliers/useSuppliers'
import { useWarehouses } from '@/features/warehouses/useWarehouses'
import CreatePurchaseOrderForm from './CreatePurchaseOrderForm.vue'

const parameters = computed(() => ({
  pageNumber: 1,
  pageSize: 100,
  isActive: true,
}))

const {
  data: suppliers,
  isPending: suppliersPending,
  isError: suppliersFailed,
  isFetching: suppliersFetching,
  refetch: refetchSuppliers,
} = useSuppliers(parameters)

const {
  data: warehouses,
  isPending: warehousesPending,
  isError: warehousesFailed,
  isFetching: warehousesFetching,
  refetch: refetchWarehouses,
} = useWarehouses()

const activeWarehouses = computed(() =>
  warehouses.value?.filter((warehouse) => warehouse.isActive) ?? [],
)

function retryOptions() {
  void refetchSuppliers()
  void refetchWarehouses()
}
</script>

<template>
  <FeedbackPanel
    v-if="suppliersFailed || warehousesFailed"
    title="Couldn't load draft options"
    role="alert"
  >
    <p>Couldn't fetch suppliers or warehouses.</p>
    <button
      type="button"
      :disabled="suppliersFetching || warehousesFetching"
      class="min-h-11 rounded-lg border border-border px-4 text-foreground disabled:opacity-60"
      @click="retryOptions"
    >
      Retry loading options
    </button>
  </FeedbackPanel>

  <FeedbackPanel
    v-else-if="suppliersPending || warehousesPending"
    title="Loading draft options"
    role="status"
  >
    <p>Fetching suppliers and warehouses.</p>
  </FeedbackPanel>

  <template v-else-if="suppliers && warehouses">
    <FeedbackPanel
      v-if="suppliers.items.length === 0 || activeWarehouses.length === 0"
      title="Draft creation is unavailable"
    >
      <p>You need at least one active supplier and one active warehouse.</p>
    </FeedbackPanel>

    <CreatePurchaseOrderForm
      v-else
      :suppliers="suppliers.items"
      :warehouses="activeWarehouses"
    />
  </template>
</template>