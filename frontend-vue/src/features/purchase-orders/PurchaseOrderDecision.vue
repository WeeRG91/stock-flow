<script setup lang="ts">
import type { PurchaseOrderDetailsDto } from '@/types/api'
import { ApiError } from '@/lib/ApiError'
import { useDecidePurchaseOrder } from './useDecidePurchaseOrder'

const props = defineProps<{
  order: PurchaseOrderDetailsDto
  isCreator: boolean
}>()

const {
  mutate,
  isPending,
  isError,
  error,
} = useDecidePurchaseOrder(props.order.id)

function decide(decision: 'approve' | 'reject') {
  if (isPending.value) return
  if (decision === 'approve' && props.isCreator) return

  mutate({
    decision,
    expectedVersion: props.order.version,
  })
}
</script>

<template>
  <section aria-label="Purchase order decision" class="space-y-3">
    <div class="flex flex-wrap gap-3">
      <button
        type="button"
        :disabled="isCreator || isPending"
        class="min-h-11 rounded-lg bg-primary px-4 font-semibold text-primary-foreground disabled:opacity-60"
        @click="decide('approve')"
      >
        Approve
      </button>

      <button
        type="button"
        :disabled="isPending"
        class="min-h-11 rounded-lg border border-border bg-card px-4 disabled:opacity-60"
        @click="decide('reject')"
      >
        Reject
      </button>
    </div>

    <p v-if="isCreator" class="text-sm text-muted-foreground">
      Another approver must approve an order you created.
    </p>

    <p v-if="isPending" role="status" class="text-sm text-muted-foreground">
      Saving decision…
    </p>

    <p v-if="isError" role="alert" class="text-sm text-red-700">
      {{ error instanceof ApiError && error.status === 409
        ? 'The order may have changed. Refresh it and review its status before trying again.'
        : error?.message ?? "Couldn't confirm the decision. Review the order before trying again." }}
    </p>
  </section>
</template>