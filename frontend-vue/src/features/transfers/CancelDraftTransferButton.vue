<script setup lang="ts">
import { ref } from "vue";
import type { TransferDetailsDto } from "@/types/api";
import { useCancelDraftTransfer } from "./useCancelDraftTransfer";

const props = defineProps<{
  transfer: TransferDetailsDto;
}>();

const submitting = ref(false);

const { mutateAsync, isPending, isError, error } = useCancelDraftTransfer(
  props.transfer.id,
);

async function cancel() {
  if (submitting.value || isPending.value) return;

  const confirmed = window.confirm(
    `Cancel this draft transfer from ${props.transfer.sourceWarehouseCode} ` +
      `to ${props.transfer.destinationWarehouseCode}?\n\n` +
      "The transfer will remain in history. No stock will be moved.",
  );

  if (!confirmed) return;

  submitting.value = true;

  try {
    await mutateAsync(props.transfer.version);
  } catch {
    // The mutation exposes the error for display below.
  } finally {
    submitting.value = false;
  }
}
</script>

<template>
  <div class="space-y-2">
    <button
      type="button"
      :disabled="submitting || isPending"
      class="min-h-11 rounded-lg bg-red-700 px-4 font-semibold text-white disabled:opacity-60"
      @click="cancel"
    >
      {{ isPending ? "Cancelling…" : "Cancel draft" }}
    </button>

    <p v-if="isError" role="alert" class="text-sm text-red-700">
      {{ error?.message }}
    </p>
  </div>
</template>
