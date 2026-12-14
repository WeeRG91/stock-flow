<script setup lang="ts">
import { computed } from "vue";
import FeedbackPanel from "@/components/FeedbackPanel.vue";
import { useWarehouses } from "@/features/warehouses/useWarehouses";
import CreateTransferForm from "./CreateTransferForm.vue";

const {
  data: warehouses,
  isPending,
  isError,
  isFetching,
  error,
  refetch,
} = useWarehouses();

const activeWarehouses = computed(
  () => warehouses.value?.filter((warehouse) => warehouse.isActive) ?? [],
);
</script>

<template>
  <FeedbackPanel
    v-if="isPending"
    title="Loading transfer options"
    role="status"
  >
    <p>Fetching available warehouses.</p>
  </FeedbackPanel>

  <FeedbackPanel
    v-else-if="isError"
    title="Couldn't load transfer options"
    role="alert"
  >
    <p>{{ error?.message }}</p>
    <button
      type="button"
      :disabled="isFetching"
      class="min-h-11 rounded-lg border border-border px-4 text-foreground disabled:opacity-60"
      @click="refetch()"
    >
      Try again
    </button>
  </FeedbackPanel>

  <FeedbackPanel
    v-else-if="activeWarehouses.length < 2"
    title="Two active warehouses are required"
  >
    <p>A transfer needs different source and destination warehouses.</p>
  </FeedbackPanel>

  <CreateTransferForm v-else :warehouses="activeWarehouses" />
</template>
