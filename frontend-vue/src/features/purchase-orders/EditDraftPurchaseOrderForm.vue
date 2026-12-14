<script setup lang="ts">
import { computed, ref, useId } from 'vue'
import type { ProductDto, PurchaseOrderDetailsDto } from '@/types/api'
import { ApiError } from '@/lib/ApiError'
import { updateDraftPurchaseOrderSchema } from './updateDraftPurchaseOrderSchema'
import { useUpdateDraftPurchaseOrder } from './useUpdateDraftPurchaseOrder'

const props = defineProps<{
  order: PurchaseOrderDetailsDto
  products: readonly ProductDto[]
}>()

const emit = defineEmits<{
  saved: []
}>()

const formId = useId()

// Capture the version and values that this editing session started with.
const originalOrder = props.order
const expectedVersion = originalOrder.version
const expectedDeliveryDate = ref(originalOrder.expectedDeliveryDate ?? '')

let nextRowId = 0

type EditableLine = {
  rowId: number
  productId: string
  orderedQuantity: number | string
  unitPrice: number | string
}

const lines = ref<EditableLine[]>(
  originalOrder.lines.map((line) => ({
    rowId: nextRowId++,
    productId: line.productId,
    orderedQuantity: line.orderedQuantity,
    unitPrice: line.unitPrice,
  })),
)

const errors = ref<Record<string, string>>({})

const productOptions = computed(() => {
  const options = new Map(
    props.products
      .filter((product) => product.isActive)
      .map((product) => [
        product.id,
        { id: product.id, label: `${product.sku} — ${product.name}` },
      ]),
  )

  for (const line of originalOrder.lines) {
    if (!options.has(line.productId)) {
      options.set(line.productId, {
        id: line.productId,
        label: `${line.productSku} — ${line.productName}`,
      })
    }
  }

  return [...options.values()]
})

const numberFields = [
  { key: 'orderedQuantity', label: 'Quantity', min: 1, step: '1' },
  { key: 'unitPrice', label: 'Unit price', min: 0, step: '0.01' },
] as const

const {
  mutate,
  isPending,
  isError,
  error,
  reset: resetMutation,
} = useUpdateDraftPurchaseOrder(originalOrder.id)

const isConflict = computed(() =>
  error.value instanceof ApiError && error.value.status === 409,
)

function addLine() {
  errors.value = {}
  lines.value.push({
    rowId: nextRowId++,
    productId: '',
    orderedQuantity: 1,
    unitPrice: 0,
  })
}

function removeLine(index: number) {
  lines.value.splice(index, 1)
  errors.value = {}
}

function submit() {
  if (isPending.value) return

  errors.value = {}
  resetMutation()

  const result = updateDraftPurchaseOrderSchema.safeParse({
    expectedDeliveryDate: expectedDeliveryDate.value,
    lines: lines.value.map(({ productId, orderedQuantity, unitPrice }) => ({
      productId,
      orderedQuantity,
      unitPrice,
    })),
  })

  if (!result.success) {
    for (const issue of result.error.issues) {
      errors.value[issue.path.join('.')] = issue.message
    }
    return
  }

  mutate(
    {
      expectedVersion,
      expectedDeliveryDate: result.data.expectedDeliveryDate || null,
      lines: result.data.lines,
    },
    { onSuccess: () => emit('saved') },
  )
}

const inputClass =
  'min-h-11 w-full min-w-0 rounded-lg border border-border bg-card px-3 text-sm ' +
  'focus-visible:outline-2 focus-visible:outline-primary aria-invalid:border-red-700'
</script>

<template>
  <form
    :aria-labelledby="`${formId}-heading`"
    novalidate
    class="space-y-4 rounded-xl border border-border bg-card p-6"
    @submit.prevent="submit"
  >
    <h2 :id="`${formId}-heading`" class="font-semibold">Edit draft</h2>

    <div class="max-w-xs space-y-2">
      <label :for="`${formId}-delivery`" class="block text-sm font-medium">
        Expected delivery date
      </label>
      <input
        :id="`${formId}-delivery`"
        v-model="expectedDeliveryDate"
        type="date"
        :disabled="isPending"
        :class="inputClass"
        :aria-invalid="Boolean(errors.expectedDeliveryDate)"
        :aria-describedby="errors.expectedDeliveryDate
          ? `${formId}-delivery-error`
          : undefined"
      />
      <p
        v-if="errors.expectedDeliveryDate"
        :id="`${formId}-delivery-error`"
        class="text-sm text-red-700"
      >
        {{ errors.expectedDeliveryDate }}
      </p>
    </div>

    <fieldset
      v-for="(line, index) in lines"
      :key="line.rowId"
      :disabled="isPending"
      class="space-y-3 rounded-lg border border-border p-4"
    >
      <legend class="px-1 text-sm font-medium">
        Line {{ index + 1 }}
      </legend>

      <div class="grid gap-4 sm:grid-cols-3">
        <div class="space-y-2">
          <label
            :for="`${formId}-${line.rowId}-product`"
            class="block text-sm font-medium"
          >
            Product
          </label>
          <select
            :id="`${formId}-${line.rowId}-product`"
            v-model="line.productId"
            :class="inputClass"
            :aria-invalid="Boolean(errors[`lines.${index}.productId`])"
            :aria-describedby="errors[`lines.${index}.productId`]
              ? `${formId}-${line.rowId}-product-error`
              : undefined"
          >
            <option value="">Select a product</option>
            <option
              v-for="product in productOptions"
              :key="product.id"
              :value="product.id"
            >
              {{ product.label }}
            </option>
          </select>
          <p
            v-if="errors[`lines.${index}.productId`]"
            :id="`${formId}-${line.rowId}-product-error`"
            class="text-sm text-red-700"
          >
            {{ errors[`lines.${index}.productId`] }}
          </p>
        </div>

        <div
          v-for="field in numberFields"
          :key="field.key"
          class="space-y-2"
        >
          <label
            :for="`${formId}-${line.rowId}-${field.key}`"
            class="block text-sm font-medium"
          >
            {{ field.label }}
            {{ field.key === 'unitPrice' ? `(${order.currency})` : '' }}
          </label>
          <input
            :id="`${formId}-${line.rowId}-${field.key}`"
            v-model.number="line[field.key]"
            type="number"
            :min="field.min"
            :step="field.step"
            :class="inputClass"
            :aria-invalid="Boolean(errors[`lines.${index}.${field.key}`])"
            :aria-describedby="errors[`lines.${index}.${field.key}`]
              ? `${formId}-${line.rowId}-${field.key}-error`
              : undefined"
          />
          <p
            v-if="errors[`lines.${index}.${field.key}`]"
            :id="`${formId}-${line.rowId}-${field.key}-error`"
            class="text-sm text-red-700"
          >
            {{ errors[`lines.${index}.${field.key}`] }}
          </p>
        </div>
      </div>

      <button
        type="button"
        class="min-h-11 rounded-lg border border-border px-4 text-sm"
        @click="removeLine(index)"
      >
        Remove line {{ index + 1 }}
      </button>
    </fieldset>

    <p v-if="isError" role="alert" class="text-sm text-red-700">
      {{ isConflict
        ? 'The draft could not be saved. Reopen the editor to review the latest version.'
        : error?.message ?? "Couldn't confirm the update. Review the order before trying again." }}
    </p>

    <div class="flex flex-wrap gap-3">
      <button
        type="button"
        :disabled="isPending"
        class="min-h-11 rounded-lg border border-border px-4 disabled:opacity-60"
        @click="addLine"
      >
        Add line
      </button>

      <button
        type="submit"
        :disabled="isPending"
        class="min-h-11 rounded-lg bg-primary px-4 font-semibold text-primary-foreground disabled:opacity-60"
      >
        {{ isPending ? 'Saving…' : 'Save lines' }}
      </button>
    </div>
  </form>
</template>