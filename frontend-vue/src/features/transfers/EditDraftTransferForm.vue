<script setup lang="ts">
import { computed, ref, useId } from "vue";
import type { ProductDto, TransferDetailsDto } from "@/types/api";
import { ApiError } from "@/lib/ApiError";
import { updateDraftTransferSchema } from "./updateDraftTransferSchema";
import { useUpdateDraftTransfer } from "./useUpdateDraftTransfer";

const props = defineProps<{
  transfer: TransferDetailsDto;
  products: readonly ProductDto[];
}>();

const emit = defineEmits<{
  saved: [];
  cancel: [];
}>();

const formId = useId();
const originalTransfer = props.transfer;

let nextRowId = 0;

type EditableLine = {
  rowId: number;
  productId: string;
  quantity: number | string;
};

const lines = ref<EditableLine[]>(
  originalTransfer.lines.map((line) => ({
    rowId: nextRowId++,
    productId: line.productId,
    quantity: line.quantity,
  })),
);

const errors = ref<Record<string, string>>({});

const activeProducts = computed(() =>
  props.products.filter((product) => product.isActive),
);

const productOptions = computed(() => {
  const options = new Map(
    activeProducts.value.map((product) => [
      product.id,
      { id: product.id, label: `${product.sku} — ${product.name}` },
    ]),
  );

  for (const line of originalTransfer.lines) {
    if (!options.has(line.productId)) {
      options.set(line.productId, {
        id: line.productId,
        label: `${line.productSku} — ${line.productName}`,
      });
    }
  }

  return [...options.values()];
});

const {
  mutate,
  isPending,
  isError,
  error,
  reset: resetMutation,
} = useUpdateDraftTransfer(originalTransfer.id);

const hasConflict = computed(
  () => error.value instanceof ApiError && error.value.status === 409,
);

const isStale = computed(
  () => props.transfer.version !== originalTransfer.version,
);

const blocked = computed(
  () => isPending.value || isStale.value || hasConflict.value,
);

function addLine() {
  if (blocked.value || activeProducts.value.length === 0) return;

  errors.value = {};
  lines.value.push({
    rowId: nextRowId++,
    productId: "",
    quantity: 1,
  });
}

function removeLine(index: number) {
  if (blocked.value) return;

  lines.value.splice(index, 1);
  errors.value = {};
}

function submit() {
  if (blocked.value) return;

  errors.value = {};
  resetMutation();

  const result = updateDraftTransferSchema.safeParse({
    lines: lines.value.map(({ productId, quantity }) => ({
      productId,
      quantity,
    })),
  });

  if (!result.success) {
    for (const issue of result.error.issues) {
      errors.value[issue.path.join(".")] = issue.message;
    }
    return;
  }

  mutate(
    {
      expectedVersion: originalTransfer.version,
      lines: result.data.lines,
    },
    { onSuccess: () => emit("saved") },
  );
}

const inputClass =
  "min-h-11 w-full min-w-0 rounded-lg border border-border bg-card px-3 text-sm " +
  "focus-visible:outline-2 focus-visible:outline-primary aria-invalid:border-red-700";
</script>

<template>
  <form
    :aria-labelledby="`${formId}-heading`"
    novalidate
    class="space-y-4 rounded-xl border border-border bg-card p-6"
    @submit.prevent="submit"
  >
    <h2 :id="`${formId}-heading`" class="font-semibold">
      Edit transfer products
    </h2>

    <fieldset :disabled="blocked" class="space-y-4">
      <legend class="mb-3 font-medium">Product lines</legend>

      <p v-if="lines.length === 0" class="text-sm text-muted-foreground">
        This draft has no products. Add a product before dispatching.
      </p>

      <div
        v-for="(line, index) in lines"
        :key="line.rowId"
        class="grid gap-4 rounded-lg border border-border p-4 sm:grid-cols-[minmax(0,1fr)_8rem_auto] sm:items-start"
      >
        <div class="space-y-2">
          <label
            :for="`${formId}-${line.rowId}-product`"
            class="block text-sm font-medium"
          >
            Product {{ index + 1 }}
          </label>

          <select
            :id="`${formId}-${line.rowId}-product`"
            v-model="line.productId"
            :class="inputClass"
            :aria-invalid="Boolean(errors[`lines.${index}.productId`])"
            :aria-describedby="
              errors[`lines.${index}.productId`]
                ? `${formId}-${line.rowId}-product-error`
                : undefined
            "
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

        <div class="space-y-2">
          <label
            :for="`${formId}-${line.rowId}-quantity`"
            class="block text-sm font-medium"
          >
            Quantity
          </label>

          <input
            :id="`${formId}-${line.rowId}-quantity`"
            v-model.number="line.quantity"
            type="number"
            min="1"
            max="2147483647"
            step="1"
            :class="inputClass"
            :aria-invalid="Boolean(errors[`lines.${index}.quantity`])"
            :aria-describedby="
              errors[`lines.${index}.quantity`]
                ? `${formId}-${line.rowId}-quantity-error`
                : undefined
            "
          />

          <p
            v-if="errors[`lines.${index}.quantity`]"
            :id="`${formId}-${line.rowId}-quantity-error`"
            class="text-sm text-red-700"
          >
            {{ errors[`lines.${index}.quantity`] }}
          </p>
        </div>

        <button
          type="button"
          :aria-label="`Remove product line ${index + 1}`"
          class="min-h-11 rounded-lg border border-border px-4 sm:mt-7"
          @click="removeLine(index)"
        >
          Remove
        </button>
      </div>

      <button
        type="button"
        :disabled="activeProducts.length === 0"
        class="min-h-11 rounded-lg border border-border px-4 disabled:opacity-60"
        @click="addLine"
      >
        Add product
      </button>
    </fieldset>

    <p v-if="isStale || hasConflict" role="alert" class="text-sm text-red-700">
      This transfer changed while you were editing. Close the editor and reopen
      it to use the latest version.
    </p>

    <p v-if="isError" role="alert" class="text-sm text-red-700">
      {{ error?.message }}
    </p>

    <div class="flex flex-wrap gap-2">
      <button
        type="submit"
        :disabled="blocked"
        class="min-h-11 rounded-lg bg-primary px-4 font-semibold text-primary-foreground disabled:opacity-60"
      >
        {{ isPending ? "Saving…" : "Save product lines" }}
      </button>

      <button
        type="button"
        :disabled="isPending"
        class="min-h-11 rounded-lg border border-border px-4 disabled:opacity-60"
        @click="emit('cancel')"
      >
        Close editor
      </button>
    </div>
  </form>
</template>
