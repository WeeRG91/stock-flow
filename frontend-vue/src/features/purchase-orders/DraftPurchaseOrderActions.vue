<script setup lang="ts">
import { computed, ref } from "vue";
import type { PurchaseOrderDetailsDto } from "@/types/api";
import { ApiError } from "@/lib/ApiError";
import DraftLineEditor from "./DraftLineEditor.vue";
import { useSubmitPurchaseOrder } from "./useSubmitPurchaseOrder";

const props = defineProps<{
  order: PurchaseOrderDetailsDto;
}>();

const isEditing = ref(false);
const hasLines = computed(() => props.order.lines.length > 0);

const { mutate, isPending, isError, error, reset } = useSubmitPurchaseOrder(
  props.order.id,
);

function openEditor() {
  if (isPending.value) return;

  reset();
  isEditing.value = true;
}

function submit() {
  if (isPending.value || !hasLines.value) return;

  mutate(props.order.version);
}
</script>

<template>
  <DraftLineEditor v-if="isEditing" :order="order" @close="isEditing = false" />

  <section v-else aria-label="Draft actions" class="space-y-3">
    <div class="flex flex-wrap gap-3">
      <button
        type="button"
        :disabled="isPending"
        class="min-h-11 rounded-lg border border-border bg-card px-4 disabled:opacity-60"
        @click="openEditor"
      >
        Edit draft lines
      </button>

      <button
        type="button"
        :disabled="!hasLines || isPending"
        class="min-h-11 rounded-lg bg-primary px-4 font-semibold text-primary-foreground disabled:opacity-60"
        @click="submit"
      >
        {{ isPending ? "Submitting…" : "Submit for approval" }}
      </button>
    </div>

    <p v-if="!hasLines" class="text-sm text-muted-foreground">
      Save at least one line before submitting this order.
    </p>

    <p v-if="isPending" role="status" class="text-sm text-muted-foreground">
      Submitting order for approval…
    </p>

    <p v-if="isError" role="alert" class="text-sm text-red-700">
      {{
        error instanceof ApiError && error.status === 409
          ? "The order may have changed. Refresh the page and review it before submitting again."
          : (error?.message ??
            "Couldn't confirm submission. Review the order before trying again.")
      }}
    </p>
  </section>
</template>
