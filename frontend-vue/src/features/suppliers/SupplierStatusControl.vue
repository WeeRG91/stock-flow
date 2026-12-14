<script setup lang="ts">
import type { SupplierDto } from '@/types/api'
import { ApiError } from '@/lib/ApiError'
import { useSetSupplierStatus } from './useSetSupplierStatus'

const props = defineProps<{
  supplier: SupplierDto
}>()

const {
  mutate,
  data,
  isPending,
  isSuccess,
  isError,
  error,
} = useSetSupplierStatus(props.supplier.id)

function toggleStatus() {
  if (isPending.value) return

  mutate(!props.supplier.isActive)
}
</script>

<template>
  <section
    aria-labelledby="supplier-status-heading"
    class="space-y-5 rounded-xl border border-border bg-card p-6 shadow-sm"
  >
    <div class="space-y-1">
      <h2 id="supplier-status-heading" class="font-semibold">
        Supplier status
      </h2>
      <p class="text-sm leading-6 text-muted-foreground">
        Deactivating a supplier preserves its record and contact information.
      </p>
    </div>

    <button
      type="button"
      :disabled="isPending"
      class="min-h-11 w-full rounded-lg border border-border px-4 text-sm font-semibold disabled:opacity-60 sm:w-auto"
      @click="toggleStatus"
    >
      {{ isPending
        ? 'Updating status…'
        : supplier.isActive
          ? 'Deactivate supplier'
          : 'Activate supplier' }}
    </button>

    <p v-if="isSuccess && data" role="status" class="text-sm text-green-800">
      Supplier {{ data.isActive ? 'activated' : 'deactivated' }} successfully.
    </p>

    <p v-if="isError" role="alert" class="text-sm text-red-700">
      {{ error instanceof ApiError
        ? error.message
        : "Couldn't confirm the status change. Refresh supplier details before trying again." }}
    </p>
  </section>
</template>