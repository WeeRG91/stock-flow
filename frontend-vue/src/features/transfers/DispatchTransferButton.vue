<script setup lang="ts">
import { ref } from "vue";
import type { TransferDetailsDto } from "@/types/api";
import { useDispatchTransfer } from "./useDispatchTransfer";

const props = defineProps<{
  transfer: TransferDetailsDto;
}>();

const submitting = ref(false);

const { mutateAsync, isPending, isError, error } = useDispatchTransfer(
  props.transfer.id,
);

async function dispatch() {
  if (submitting.value || isPending.value || props.transfer.lines.length === 0)
    return;

  const quantities = props.transfer.lines
    .map((line) => `${line.productSku}: ${line.quantity} units`)
    .join("\n");

  const confirmed = window.confirm(
    `Dispatch the saved transfer from ${props.transfer.sourceWarehouseCode} ` +
      `to ${props.transfer.destinationWarehouseCode}?\n\n` +
      `${quantities}\n\n` +
      "This deducts stock from the source warehouse. " +
      "Destination stock increases only when receiving is confirmed.",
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
      :disabled="submitting || isPending || transfer.lines.length === 0"
      class="min-h-11 rounded-lg bg-primary px-4 font-semibold text-primary-foreground disabled:opacity-60"
      @click="dispatch"
    >
      {{ isPending ? "Dispatching…" : "Dispatch transfer" }}
    </button>

    <p v-if="transfer.lines.length === 0" class="text-sm text-muted-foreground">
      Add and save product lines before dispatching.
    </p>

    <p v-if="isError" role="alert" class="text-sm text-red-700">
      {{ error?.message }}
    </p>
  </div>
</template>
