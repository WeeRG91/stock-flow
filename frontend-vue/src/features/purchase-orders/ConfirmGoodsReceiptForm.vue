<script setup lang="ts">
import { computed, ref, shallowRef, useId } from 'vue'
import type {
  ConfirmGoodsReceiptRequest,
  PurchaseOrderDetailsDto,
} from '@/types/api'
import { ApiError } from '@/lib/ApiError'
import { useConfirmGoodsReceipt } from './useConfirmGoodsReceipt'

const props = defineProps<{
  order: PurchaseOrderDetailsDto
}>()

const formId = useId()
const quantities = ref<Record<string, string | number>>({})

const attempt = shallowRef<ConfirmGoodsReceiptRequest | null>(null)

const validationError = ref<{
  message: string
  lineId?: string
} | null>(null)

const openLines = computed(() =>
  props.order.lines.filter((line) => line.remainingQuantity > 0),
)

const {
  mutate,
  isPending,
  isError,
  isSuccess,
  error,
  reset,
} = useConfirmGoodsReceipt(props.order.id)

function send(request: ConfirmGoodsReceiptRequest) {
  if (isPending.value) return

  mutate(request, {
    onSuccess: () => {
      attempt.value = null
      quantities.value = {}
    },
  })
}

function retry() {
  if (attempt.value) send(attempt.value)
}

function submit() {
  if (isPending.value || attempt.value) return

  validationError.value = null
  reset()

  const lines: ConfirmGoodsReceiptRequest['lines'] = []

  for (const line of openLines.value) {
    const entered = String(quantities.value[line.id] ?? '').trim()
    if (!entered) continue

    const quantity = Number(entered)

    if (
      !Number.isInteger(quantity) ||
      quantity < 1 ||
      quantity > line.remainingQuantity
    ) {
      validationError.value = {
        lineId: line.id,
        message: `Enter a whole number from 1 to ${line.remainingQuantity} for ${line.productName}.`,
      }

      document.getElementById(`${formId}-${line.id}`)?.focus()
      return
    }

    lines.push({
      purchaseOrderLineId: line.id,
      receivedQuantity: quantity,
    })
  }

  if (lines.length === 0) {
    validationError.value = {
      message: 'Enter a quantity for at least one order line.',
    }
    return
  }

  const request: ConfirmGoodsReceiptRequest = {
    receiptId: crypto.randomUUID(),
    expectedVersion: props.order.version,
    lines,
  }

  attempt.value = request
  send(request)
}
</script>

<template>
  <form
    v-if="openLines.length > 0 || attempt"
    :aria-labelledby="`${formId}-heading`"
    novalidate
    class="space-y-4 rounded-xl border border-border bg-card p-6 shadow-sm"
    @submit.prevent="submit"
  >
    <h2 :id="`${formId}-heading`" class="font-semibold">
      Receive delivery
    </h2>

    <p class="text-sm text-muted-foreground">
      Enter the units that arrived. Leave other lines blank.
    </p>

    <fieldset :disabled="attempt !== null" class="space-y-4">
      <div
        v-for="line in openLines"
        :key="line.id"
        class="space-y-2"
      >
        <label
          :for="`${formId}-${line.id}`"
          class="block text-sm font-medium"
        >
          {{ line.productName }} ({{ line.productSku }})
        </label>

        <input
          :id="`${formId}-${line.id}`"
          v-model="quantities[line.id]"
          type="number"
          min="1"
          :max="line.remainingQuantity"
          step="1"
          :aria-invalid="validationError?.lineId === line.id"
          :aria-describedby="validationError?.lineId === line.id
            ? `${formId}-${line.id}-remaining ${formId}-${line.id}-error`
            : `${formId}-${line.id}-remaining`"
          class="min-h-11 w-full rounded-lg border border-border bg-card px-3 text-sm focus-visible:outline-2 focus-visible:outline-primary aria-invalid:border-red-700"
          @input="validationError = null"
        />

        <p
          :id="`${formId}-${line.id}-remaining`"
          class="text-sm text-muted-foreground"
        >
          {{ line.remainingQuantity }} remaining
        </p>

        <p
          v-if="validationError?.lineId === line.id"
          :id="`${formId}-${line.id}-error`"
          role="alert"
          class="text-sm text-red-700"
        >
          {{ validationError.message }}
        </p>
      </div>
    </fieldset>

    <p
      v-if="validationError && !validationError.lineId"
      role="alert"
      class="text-sm text-red-700"
    >
      {{ validationError.message }}
    </p>

    <p v-if="isError" role="alert" class="text-sm text-red-700">
      {{ error instanceof ApiError && error.status === 409
        ? 'Retry confirmation to check whether this delivery was already recorded. If the conflict persists, reload the order and review received quantities before starting another delivery.'
        : error?.message ?? "Couldn't confirm the delivery. Retry confirmation with the same receipt." }}
    </p>

    <p v-if="isPending" role="status" class="text-sm text-muted-foreground">
      Confirming delivery…
    </p>

    <p v-if="isSuccess" role="status" class="text-sm text-green-800">
      Delivery confirmed.
    </p>

    <button
      v-if="attempt && isError"
      type="button"
      :disabled="isPending"
      class="min-h-11 rounded-lg bg-primary px-4 font-semibold text-primary-foreground disabled:opacity-60"
      @click="retry"
    >
      Retry confirmation
    </button>

    <button
      v-else
      type="submit"
      :disabled="attempt !== null || openLines.length === 0"
      class="min-h-11 rounded-lg bg-primary px-4 font-semibold text-primary-foreground disabled:opacity-60"
    >
      {{ isPending ? 'Confirming…' : 'Confirm delivery' }}
    </button>
  </form>

  <p v-else-if="isSuccess" role="status" class="text-sm text-green-800">
    Delivery confirmed.
  </p>
</template>