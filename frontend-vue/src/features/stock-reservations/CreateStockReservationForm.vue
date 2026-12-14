<script setup lang="ts">
import { computed, reactive, ref, shallowRef, toRef, useId } from "vue";
import { RouterLink } from "vue-router";
import type {
  CreateStockReservationRequest,
  ProductDto,
  WarehouseDto,
} from "@/types/api";
import { ApiError } from "@/lib/ApiError";
import { createStockReservationSchema } from "./createStockReservationSchema";
import { useCreateStockReservation } from "./useCreateStockReservation";
import { useReservationAvailability } from "./useReservationAvailability";

const props = defineProps<{
  products: readonly ProductDto[];
  warehouses: readonly WarehouseDto[];
}>();

const formId = useId();

function initialValues() {
  return {
    productId: "",
    warehouseId: "",
    quantity: 1 as number | string,
    reference: "",
  };
}

const form = reactive(initialValues());
const errors = ref<Record<string, string>>({});
const attempt = shallowRef<CreateStockReservationRequest | null>(null);
const submitting = ref(false);

const activeProducts = computed(() =>
  props.products.filter((product) => product.isActive),
);

const activeWarehouses = computed(() =>
  props.warehouses.filter((warehouse) => warehouse.isActive),
);

const selectionFields = computed(() => [
  {
    name: "productId" as const,
    label: "Product",
    options: activeProducts.value.map((product) => ({
      id: product.id,
      label: `${product.sku} — ${product.name}`,
    })),
  },
  {
    name: "warehouseId" as const,
    label: "Warehouse",
    options: activeWarehouses.value.map((warehouse) => ({
      id: warehouse.id,
      label: `${warehouse.code} — ${warehouse.name}`,
    })),
  },
]);

const hasSelection = computed(
  () => form.productId.length > 0 && form.warehouseId.length > 0,
);

const {
  data: availability,
  isPending: availabilityPending,
  isError: availabilityFailed,
  isFetching: availabilityFetching,
  isSuccess: availabilityReady,
  error: availabilityError,
  refetch: refetchAvailability,
} = useReservationAvailability(
  toRef(form, "productId"),
  toRef(form, "warehouseId"),
);

const balance = computed(() => availability.value?.items[0]);

const {
  mutateAsync,
  data,
  isPending,
  isError,
  isSuccess,
  error,
  reset: resetMutation,
} = useCreateStockReservation();

async function sendRequest(request: CreateStockReservationRequest) {
  if (submitting.value || isPending.value) return;

  submitting.value = true;
  attempt.value = request;

  try {
    await mutateAsync(request);
    attempt.value = null;
    Object.assign(form, initialValues());
  } catch (error) {
    if (error instanceof ApiError && error.status === 400) {
      attempt.value = null;
    }
  } finally {
    submitting.value = false;
  }
}

function submit() {
  if (submitting.value || isPending.value) return;

  if (attempt.value) {
    void sendRequest(attempt.value);
    return;
  }

  errors.value = {};
  resetMutation();

  const result = createStockReservationSchema.safeParse(form);

  if (!result.success) {
    for (const issue of result.error.issues) {
      errors.value[issue.path.join(".")] = issue.message;
    }
    return;
  }

  if (
    !availabilityReady.value ||
    availabilityFetching.value ||
    !balance.value
  ) {
    errors.value.root = "Wait for availability to load successfully.";
    return;
  }

  const values = result.data;

  if (
    !activeProducts.value.some((product) => product.id === values.productId) ||
    !activeWarehouses.value.some(
      (warehouse) => warehouse.id === values.warehouseId,
    )
  ) {
    errors.value.root = "Select an active product and warehouse.";
    return;
  }

  if (values.quantity > balance.value.quantityAvailable) {
    errors.value.quantity = "Quantity exceeds the currently available stock.";
    return;
  }

  void sendRequest({
    requestId: crypto.randomUUID(),
    inventoryId: balance.value.inventoryId,
    quantity: values.quantity,
    reference: values.reference,
  });
}

const inputClass =
  "min-h-11 w-full min-w-0 rounded-lg border border-border bg-card px-3 text-sm " +
  "focus-visible:outline-2 focus-visible:outline-primary aria-invalid:border-red-700";
</script>

<template>
  <form
    :aria-labelledby="`${formId}-heading`"
    novalidate
    class="space-y-6 rounded-xl border border-border bg-card p-6 shadow-sm"
    @submit.prevent="submit"
  >
    <div class="space-y-1">
      <h2 :id="`${formId}-heading`" class="font-semibold">Reserve stock</h2>
      <p class="text-sm text-muted-foreground">
        Allocate available stock without changing the physical balance.
      </p>
    </div>

    <fieldset :disabled="attempt !== null" class="min-w-0 space-y-6">
      <div class="grid gap-5 sm:grid-cols-2">
        <div
          v-for="field in selectionFields"
          :key="field.name"
          class="space-y-2"
        >
          <label
            :for="`${formId}-${field.name}`"
            class="block text-sm font-medium"
          >
            {{ field.label }}
          </label>

          <select
            :id="`${formId}-${field.name}`"
            v-model="form[field.name]"
            :class="inputClass"
            :aria-invalid="Boolean(errors[field.name])"
            :aria-describedby="
              errors[field.name] ? `${formId}-${field.name}-error` : undefined
            "
          >
            <option value="">Select a {{ field.label.toLowerCase() }}</option>
            <option
              v-for="option in field.options"
              :key="option.id"
              :value="option.id"
            >
              {{ option.label }}
            </option>
          </select>

          <p
            v-if="errors[field.name]"
            :id="`${formId}-${field.name}-error`"
            class="text-sm text-red-700"
          >
            {{ errors[field.name] }}
          </p>
        </div>
      </div>

      <div aria-live="polite" class="text-sm">
        <p v-if="!hasSelection" class="text-muted-foreground">
          Select a product and warehouse to check availability.
        </p>

        <p v-else-if="availabilityPending" role="status">
          Checking availability…
        </p>

        <div v-else-if="availabilityFailed" role="alert" class="space-y-2">
          <p class="text-red-700">{{ availabilityError?.message }}</p>
          <button
            type="button"
            :disabled="availabilityFetching"
            class="min-h-11 rounded-lg border border-border px-4 disabled:opacity-60"
            @click="refetchAvailability()"
          >
            Try again
          </button>
        </div>

        <p v-else-if="!balance" class="text-muted-foreground">
          No inventory balance exists for this product and warehouse. Receive
          stock first.
        </p>

        <dl v-else class="grid grid-cols-3 gap-4 rounded-lg bg-muted p-4">
          <div>
            <dt class="text-muted-foreground">On hand</dt>
            <dd class="font-semibold">{{ balance.quantityOnHand }}</dd>
          </div>
          <div>
            <dt class="text-muted-foreground">Reserved</dt>
            <dd class="font-semibold">{{ balance.quantityReserved }}</dd>
          </div>
          <div>
            <dt class="text-muted-foreground">Available</dt>
            <dd class="font-semibold">{{ balance.quantityAvailable }}</dd>
          </div>
        </dl>
      </div>

      <div class="grid gap-5 sm:grid-cols-[10rem_minmax(0,1fr)]">
        <div class="space-y-2">
          <label :for="`${formId}-quantity`" class="block text-sm font-medium">
            Quantity
          </label>
          <input
            :id="`${formId}-quantity`"
            v-model.number="form.quantity"
            type="number"
            min="1"
            max="2147483647"
            step="1"
            :class="inputClass"
            :aria-invalid="Boolean(errors.quantity)"
            :aria-describedby="
              errors.quantity ? `${formId}-quantity-error` : undefined
            "
          />
          <p
            v-if="errors.quantity"
            :id="`${formId}-quantity-error`"
            class="text-sm text-red-700"
          >
            {{ errors.quantity }}
          </p>
        </div>

        <div class="space-y-2">
          <label :for="`${formId}-reference`" class="block text-sm font-medium">
            Reference
          </label>
          <input
            :id="`${formId}-reference`"
            v-model="form.reference"
            type="text"
            placeholder="For example: customer order SO-1042"
            :class="inputClass"
            :aria-invalid="Boolean(errors.reference)"
            :aria-describedby="
              errors.reference ? `${formId}-reference-error` : undefined
            "
          />
          <p
            v-if="errors.reference"
            :id="`${formId}-reference-error`"
            class="text-sm text-red-700"
          >
            {{ errors.reference }}
          </p>
        </div>
      </div>
    </fieldset>

    <p v-if="errors.root" role="alert" class="text-sm text-red-700">
      {{ errors.root }}
    </p>

    <button
      type="submit"
      :disabled="submitting || isPending"
      class="min-h-11 rounded-lg bg-primary px-4 font-semibold text-primary-foreground disabled:opacity-60"
    >
      {{
        isPending
          ? "Reserving stock…"
          : attempt
            ? "Retry same reservation"
            : "Reserve stock"
      }}
    </button>

    <p v-if="isSuccess && data" role="status" class="text-sm text-green-800">
      Reservation confirmed.
      <RouterLink
        :to="{
          name: 'stock-reservation-details',
          params: { id: data.reservationId },
        }"
        class="rounded-sm underline underline-offset-4"
      >
        View reservation
      </RouterLink>
    </p>

    <div v-if="isError" role="alert" class="space-y-2 text-sm text-red-700">
      <p>
        {{
          error instanceof ApiError
            ? error.message
            : "Couldn't confirm the result. Check your connection."
        }}
      </p>
      <p v-if="attempt">
        Your original request has been retained. Retry the same reservation to
        check its outcome without creating another. You can also review the
        reservation list.
      </p>
    </div>
  </form>
</template>
