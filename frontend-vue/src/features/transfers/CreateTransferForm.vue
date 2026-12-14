<script setup lang="ts">
import { reactive, ref, useId } from "vue";
import { RouterLink } from "vue-router";
import type { WarehouseDto } from "@/types/api";
import { ApiError } from "@/lib/ApiError";
import {
  createTransferSchema,
  type CreateTransferFormValues,
} from "./createTransferSchema";
import { useCreateTransfer } from "./useCreateTransfer";

defineProps<{
  warehouses: readonly WarehouseDto[];
}>();

const formId = useId();

const fields = [
  { name: "sourceWarehouseId", label: "Source warehouse" },
  { name: "destinationWarehouseId", label: "Destination warehouse" },
] as const;

type WarehouseField = (typeof fields)[number]["name"];

const form = reactive<CreateTransferFormValues>({
  sourceWarehouseId: "",
  destinationWarehouseId: "",
  lines: [],
});

const errors = ref<Partial<Record<WarehouseField, string>>>({});

const {
  mutate,
  data,
  isPending,
  isError,
  isSuccess,
  error,
  reset: resetMutation,
} = useCreateTransfer();

function submit() {
  if (isPending.value) return;

  errors.value = {};
  resetMutation();

  const result = createTransferSchema.safeParse(form);

  if (!result.success) {
    for (const issue of result.error.issues) {
      const field = issue.path[0];

      if (field === "sourceWarehouseId" || field === "destinationWarehouseId") {
        errors.value[field] = issue.message;
      }
    }
    return;
  }

  mutate(result.data, {
    onSuccess: () => {
      form.sourceWarehouseId = "";
      form.destinationWarehouseId = "";
    },
  });
}
</script>

<template>
  <form
    :aria-labelledby="`${formId}-heading`"
    novalidate
    class="space-y-4 rounded-xl border border-border bg-card p-6 shadow-sm"
    @submit.prevent="submit"
  >
    <h2 :id="`${formId}-heading`" class="font-semibold">
      Create transfer draft
    </h2>

    <fieldset :disabled="isPending" class="grid gap-4 sm:grid-cols-2">
      <div v-for="field in fields" :key="field.name" class="space-y-2">
        <label
          :for="`${formId}-${field.name}`"
          class="block text-sm font-medium"
        >
          {{ field.label }}
        </label>

        <select
          :id="`${formId}-${field.name}`"
          v-model="form[field.name]"
          :aria-invalid="Boolean(errors[field.name])"
          :aria-describedby="
            errors[field.name] ? `${formId}-${field.name}-error` : undefined
          "
          class="min-h-11 w-full rounded-lg border border-border bg-card px-3 text-sm focus-visible:outline-2 focus-visible:outline-primary aria-invalid:border-red-700"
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
          v-if="errors[field.name]"
          :id="`${formId}-${field.name}-error`"
          class="text-sm text-red-700"
        >
          {{ errors[field.name] }}
        </p>
      </div>
    </fieldset>

    <p v-if="isError" role="alert" class="text-sm text-red-700">
      {{
        error instanceof ApiError
          ? error.message
          : "Couldn't confirm creation. Check the transfer list before submitting again."
      }}
    </p>

    <p v-if="isSuccess && data" role="status" class="text-sm text-green-800">
      Draft created.
      <RouterLink
        :to="{ name: 'transfer-details', params: { id: data.transferId } }"
        class="rounded-sm underline underline-offset-4"
      >
        Open transfer
      </RouterLink>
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
