<script setup lang="ts">
import { computed, nextTick, ref, watch } from 'vue'
import type { ProductDto, WarehouseDto } from '@/types/api'
import { ApiError } from '@/lib/ApiError'
import { useReceiveStock } from './useReceiveStock'
import { receiveStockSchema, type ReceiveStockFormValues } from './receiveStockSchema'

const props = defineProps<{
  products: readonly ProductDto[]
  warehouses: readonly WarehouseDto[]
}>()

const productId = ref('')
const warehouseId = ref('')
const quantity = ref<number | string>(1)
type FieldName = keyof ReceiveStockFormValues
const errors = ref<Partial<Record<FieldName, string>>>({})
const touched = ref<Partial<Record<FieldName, boolean>>>({})
const productInput = ref<HTMLSelectElement | null>(null)
const warehouseInput = ref<HTMLSelectElement | null>(null)
const quantityInput = ref<HTMLInputElement | null>(null)

function validateField(field: FieldName) {
  touched.value[field] = true
  const values = { productId: productId.value, warehouseId: warehouseId.value, quantity: quantity.value }
  const result = receiveStockSchema.shape[field].safeParse(values[field])

  if (result.success) delete errors.value[field]
  else errors.value[field] = result.error.issues[0]?.message
}

watch(productId, () => {
  if (touched.value.productId) validateField('productId')
})
watch(warehouseId, () => {
  if (touched.value.warehouseId) validateField('warehouseId')
})
watch(quantity, () => {
  if (touched.value.quantity) validateField('quantity')
})

async function focusFirstError() {
  await nextTick()
  if (errors.value.productId) productInput.value?.focus()
  else if (errors.value.warehouseId) warehouseInput.value?.focus()
  else if (errors.value.quantity) quantityInput.value?.focus()
}

const activeProducts = computed(() =>
  props.products.filter((product) => product.isActive),
)

const activeWarehouses = computed(() =>
  props.warehouses.filter((warehouse) => warehouse.isActive),
)

const canSubmit = computed(() =>
  activeProducts.value.length > 0 &&
  activeWarehouses.value.length > 0,
)

const {
  mutate,
  data,
  isPending,
  isSuccess,
  isError,
  error,
  reset,
} = useReceiveStock()

const serverMessages = computed(() => {
  if (!(error.value instanceof ApiError)) return []

  const knownFields = ['productId', 'ProductId', 'warehouseId', 'WarehouseId', 'quantity', 'Quantity']
  return Object.entries(error.value.problem?.errors ?? {})
    .filter(([field]) => !knownFields.includes(field))
    .flatMap(([, messages]) => messages)
})

const isConflict = computed(() =>
  error.value instanceof ApiError && error.value.status === 409,
)

const inputClass =
  'min-h-11 w-full min-w-0 rounded-lg border border-border bg-card px-3 text-sm ' +
  'focus-visible:outline-2 focus-visible:outline-primary aria-invalid:border-red-700'

function submit() {
  if (isPending.value || !canSubmit.value) return

  reset()
  errors.value = {}
  touched.value = { productId: true, warehouseId: true, quantity: true }
  const result = receiveStockSchema.safeParse({
    productId: productId.value,
    warehouseId: warehouseId.value,
    quantity: quantity.value,
  })

  if (!result.success) {
    for (const issue of result.error.issues) {
      const field = issue.path[0]
      if ((field === 'productId' || field === 'warehouseId' || field === 'quantity') && !errors.value[field]) {
        errors.value[field] = issue.message
      }
    }
    focusFirstError()
    return
  }

  mutate(
    result.data,
    {
      onSuccess: () => {
        errors.value = {}
        touched.value = {}
        productId.value = ''
        warehouseId.value = ''
        quantity.value = 1
      },
      onError: (error) => {
        if (!(error instanceof ApiError) || error.status !== 400) return
        const serverErrors = error.problem?.errors
        if (!serverErrors) return

        for (const [field, serverField] of [
          ['productId', 'ProductId'],
          ['warehouseId', 'WarehouseId'],
          ['quantity', 'Quantity'],
        ] as const) {
          const messages = serverErrors[field] ?? serverErrors[serverField]
          if (messages?.length) errors.value[field] = messages.join(' ')
        }
        focusFirstError()
      },
    },
  )
}
</script>

<template>
  <form
    novalidate
    aria-labelledby="receive-stock-heading"
    class="space-y-6 rounded-xl border border-border bg-card p-6 shadow-sm"
    @submit.prevent="submit"
  >
    <div class="space-y-1">
      <h2 id="receive-stock-heading" class="font-semibold">
        Receive stock
      </h2>
      <p class="text-sm leading-6 text-muted-foreground">
        Record incoming units for a product at the selected warehouse.
      </p>
    </div>

    <fieldset
      :disabled="isPending"
      class="grid min-w-0 items-start gap-5 md:grid-cols-[minmax(0,1fr)_minmax(0,1fr)_8rem]"
    >
      <div class="space-y-2">
        <label for="receive-product" class="block text-sm font-medium">
          Product
        </label>
        <select
          id="receive-product"
          ref="productInput"
          v-model="productId"
          required
          :class="inputClass"
          :aria-invalid="Boolean(errors.productId)"
          :aria-describedby="errors.productId ? 'receive-product-error' : undefined"
          @blur="validateField('productId')"
        >
          <option value="">Select a product</option>
          <option
            v-for="product in activeProducts"
            :key="product.id"
            :value="product.id"
          >
            {{ product.sku }} — {{ product.name }}
          </option>
        </select>
        <p v-if="errors.productId" id="receive-product-error" role="alert" class="text-sm text-red-700">
          {{ errors.productId }}
        </p>
      </div>

      <div class="space-y-2">
        <label for="receive-warehouse" class="block text-sm font-medium">
          Warehouse
        </label>
        <select
          id="receive-warehouse"
          ref="warehouseInput"
          v-model="warehouseId"
          required
          :class="inputClass"
          :aria-invalid="Boolean(errors.warehouseId)"
          :aria-describedby="errors.warehouseId ? 'receive-warehouse-error' : undefined"
          @blur="validateField('warehouseId')"
        >
          <option value="">Select a warehouse</option>
          <option
            v-for="warehouse in activeWarehouses"
            :key="warehouse.id"
            :value="warehouse.id"
          >
            {{ warehouse.code }} — {{ warehouse.name }}
          </option>
        </select>
        <p v-if="errors.warehouseId" id="receive-warehouse-error" role="alert" class="text-sm text-red-700">
          {{ errors.warehouseId }}
        </p>
      </div>

      <div class="space-y-2">
        <label for="receive-quantity" class="block text-sm font-medium">
          Quantity
        </label>
        <input
          id="receive-quantity"
          ref="quantityInput"
          v-model.number="quantity"
          type="number"
          required
          min="1"
          max="2147483647"
          step="1"
          :class="inputClass"
          :aria-invalid="Boolean(errors.quantity)"
          :aria-describedby="errors.quantity ? 'receive-quantity-error' : undefined"
          @blur="validateField('quantity')"
        />
        <p v-if="errors.quantity" id="receive-quantity-error" role="alert" class="text-sm text-red-700">
          {{ errors.quantity }}
        </p>
      </div>
    </fieldset>

    <p v-if="!canSubmit" class="text-sm text-muted-foreground">
      Stock receipt requires an active product and an active warehouse.
    </p>

    <button
      type="submit"
      :disabled="isPending || !canSubmit"
      class="min-h-11 rounded-lg bg-primary px-4 py-2 font-semibold text-primary-foreground disabled:opacity-60"
    >
      {{ isPending ? 'Receiving stock…' : 'Receive stock' }}
    </button>

    <p v-if="isPending" role="status" class="text-sm text-muted-foreground">
      Recording stock receipt…
    </p>

    <p v-if="isSuccess && data" role="status" class="text-sm text-green-800">
      Stock received successfully. Quantity on hand: {{ data.quantityOnHand }}.
    </p>

    <div v-if="isError" role="alert" class="space-y-2 text-sm text-red-700">
      <p>
        {{ error instanceof ApiError
          ? error.message
          : "Couldn't confirm the receipt. Check your connection and inventory before submitting again." }}
      </p>

      <ul v-if="serverMessages.length" class="list-disc pl-5">
        <li v-for="(message, index) in serverMessages" :key="index">
          {{ message }}
        </li>
      </ul>

      <p v-if="isConflict">
        Review the latest inventory before submitting again.
        If inventory couldn't refresh, use its Try again button.
      </p>
    </div>
  </form>
</template>
