<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import FeedbackPanel from '@/components/FeedbackPanel.vue'
import InventoryTable from './InventoryTable.vue'
import { useInventory } from './useInventory'
import type { InventoryFilters } from './api'

const props = defineProps<{
  filters: InventoryFilters
}>()

const pageNumber = ref(1)
const pageSize = 20

const filters = computed(() => ({
  productId: props.filters.productId,
  warehouseId: props.filters.warehouseId,
}))

watch(
  [
    () => props.filters.productId,
    () => props.filters.warehouseId,
  ],
  () => {
    pageNumber.value = 1
  },
  { flush: 'sync' },
)

const {
  data,
  isPending,
  isError,
  isFetching,
  isSuccess,
  error,
  refetch,
} = useInventory(pageNumber, pageSize, filters)

const totalPages = computed(() =>
  Math.max(1, Math.ceil((data.value?.totalCount ?? 0) / pageSize)),
)
</script>

<template>
  <section aria-label="Inventory balances" class="space-y-4">
    <FeedbackPanel
      v-if="isPending"
      title="Loading balances"
      role="status"
    >
      <p>Fetching current stock balances…</p>
    </FeedbackPanel>

    <FeedbackPanel
      v-else-if="isError"
      title="Couldn't load balances"
      role="alert"
    >
      <p>{{ error?.message ?? "Couldn't fetch stock balances." }}</p>

      <button
        type="button"
        :disabled="isFetching"
        class="min-h-11 rounded-lg border border-border px-4 text-foreground disabled:opacity-60"
        @click="refetch()"
      >
        {{ isFetching ? 'Retrying…' : 'Try again' }}
      </button>
    </FeedbackPanel>

    <template v-else-if="data">
      <FeedbackPanel
        v-if="data.items.length === 0"
        title="No balances to display"
      >
        <p>
          {{ data.totalCount === 0
            ? 'No inventory balances have been recorded for this selection.'
            : 'This page is empty. Return to a previous page.' }}
        </p>
      </FeedbackPanel>

      <InventoryTable v-else :items="data.items" />
    </template>

    <nav
      aria-label="Stock balance pagination"
      class="flex flex-wrap items-center justify-between gap-3"
    >
      <button
        type="button"
        :disabled="pageNumber <= 1 || isFetching"
        class="min-h-11 rounded-lg border border-border bg-card px-4 disabled:opacity-60"
        @click="pageNumber--"
      >
        Previous
      </button>

      <p role="status" class="text-sm text-muted-foreground">
        Page {{ pageNumber }}
        <template v-if="isSuccess && data">
          of {{ totalPages }} · {{ data.totalCount }} balances
        </template>
      </p>

      <button
        type="button"
        :disabled="!isSuccess || pageNumber >= totalPages || isFetching"
        class="min-h-11 rounded-lg border border-border bg-card px-4 disabled:opacity-60"
        @click="pageNumber++"
      >
        Next
      </button>
    </nav>
  </section>
</template>