<script setup lang="ts">
import { reactive, ref, useId } from "vue";
import type { SupplierDto, WarehouseDto } from "@/types/api";
import { ApiError } from "@/lib/ApiError";
import {
  createPurchaseOrderSchema,
  type CreatePurchaseOrderFormValues,
} from "./createPurchaseOrderSchema";
import { useCreatePurchaseOrder } from "./useCreatePurchaseOrder";

defineProps<{
  suppliers: readonly SupplierDto[];
  warehouses: readonly WarehouseDto[];
}>();

const formId = useId();
const form = reactive<CreatePurchaseOrderFormValues>({
  supplierId: "",
  warehouseId: "",
});

type FieldName = keyof CreatePurchaseOrderFormValues;
const errors = ref<Partial<Record<FieldName, string>>>({});

const {
  mutate,
  data,
  isPending,
  isError,
  isSuccess,
  error,
  reset: resetMutation,
} = useCreatePurchaseOrder();

function submit() {
  if (isPending.value) return;

  errors.value = {};
  resetMutation();

  const result = createPurchaseOrderSchema.safeParse(form);

  if (!result.success) {
    for (const issue of result.error.issues) {
      const field = issue.path[0];

      if (field === "supplierId" || field === "warehouseId") {
        errors.value[field] = issue.message;
      }
    }
    return;
  }

  mutate(
    { ...result.data, lines: [] },
    {
      onSuccess: () => {
        form.supplierId = "";
        form.warehouseId = "";
      },
      onError: (error) => {
        if (!(error instanceof ApiError) || error.status !== 400) return;

        const serverErrors = error.problem?.errors;
        if (!serverErrors) return;

        const fields = [
          ["supplierId", "SupplierId"],
          ["warehouseId", "WarehouseId"],
        ] as const;

        for (const [field, serverField] of fields) {
          const messages = serverErrors[field] ?? serverErrors[serverField];
          if (messages?.length) errors.value[field] = messages.join(" ");
        }
      },
    },
  );
}

const selectClass =
  "min-h-11 w-full rounded-lg border border-border bg-card px-3 text-sm " +
  "focus-visible:outline-2 focus-visible:outline-primary aria-invalid:border-red-700";
</script>

<template>
  <form
    :aria-labelledby="`${formId}-heading`"
    novalidate
    class="space-y-4 rounded-xl border border-border bg-card p-6 shadow-sm"
    @submit.prevent="submit"
  >
    <h2 :id="`${formId}-heading`" class="font-semibold">
      Create purchase order draft
    </h2>

    <fieldset :disabled="isPending" class="grid gap-4 sm:grid-cols-2">
      <div class="space-y-2">
        <label :for="`${formId}-supplier`" class="block text-sm font-medium">
          Supplier
        </label>
        <select
          :id="`${formId}-supplier`"
          v-model="form.supplierId"
          :class="selectClass"
          :aria-invalid="Boolean(errors.supplierId)"
          :aria-describedby="
            errors.supplierId ? `${formId}-supplier-error` : undefined
          "
        >
          <option value="">Select a supplier</option>
          <option
            v-for="supplier in suppliers"
            :key="supplier.id"
            :value="supplier.id"
          >
            {{ supplier.code }} — {{ supplier.name }}
          </option>
        </select>
        <p
          v-if="errors.supplierId"
          :id="`${formId}-supplier-error`"
          class="text-sm text-red-700"
        >
          {{ errors.supplierId }}
        </p>
      </div>

      <div class="space-y-2">
        <label :for="`${formId}-warehouse`" class="block text-sm font-medium">
          Warehouse
        </label>
        <select
          :id="`${formId}-warehouse`"
          v-model="form.warehouseId"
          :class="selectClass"
          :aria-invalid="Boolean(errors.warehouseId)"
          :aria-describedby="
            errors.warehouseId ? `${formId}-warehouse-error` : undefined
          "
        >
          <option value="">Select a warehouse</option>
          <option
            v-for="warehouse in warehouses"
            :key="warehouse.id"
            :value="warehouse.id"
          >
            {{ warehouse.code }} — {{ warehouse.name }}
          </option>
        </select>
        <p
          v-if="errors.warehouseId"
          :id="`${formId}-warehouse-error`"
          class="text-sm text-red-700"
        >
          {{ errors.warehouseId }}
        </p>
      </div>
    </fieldset>

    <p v-if="isError" role="alert" class="text-sm text-red-700">
      {{
        error instanceof ApiError
          ? error.message
          : "Couldn't confirm creation. Check the order list before submitting again."
      }}
    </p>

    <p v-if="isSuccess && data" role="status" class="text-sm text-green-800">
      Draft {{ data.orderNumber }} created.
    </p>

    <button
      type="submit"
      :disabled="isPending"
      class="min-h-11 rounded-lg bg-primary px-4 font-semibold text-primary-foreground disabled:opacity-60"
    >
      {{ isPending ? "Creating draft…" : "Create draft" }}
    </button>
  </form>
</template>
