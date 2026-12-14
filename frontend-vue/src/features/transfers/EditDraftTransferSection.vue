<script setup lang="ts">
import { ref } from "vue";
import FeedbackPanel from "@/components/FeedbackPanel.vue";
import { useProducts } from "@/features/products/useProducts";
import type { TransferDetailsDto } from "@/types/api";
import EditDraftTransferForm from "./EditDraftTransferForm.vue";

defineProps<{
  transfer: TransferDetailsDto;
}>();

const editing = ref(false);

const {
  data: products,
  isPending,
  isError,
  isFetching,
  error,
  refetch,
} = useProducts();
</script>

<template>
  <button
    v-if="!editing"
    type="button"
    class="min-h-11 rounded-lg border border-border bg-card px-4"
    @click="editing = true"
  >
    Edit product lines
  </button>

  <section v-else aria-label="Transfer draft editor" class="w-full basis-full space-y-4">
    <FeedbackPanel
      v-if="isPending"
      title="Loading product options"
      role="status"
    >
      <p>Fetching available products.</p>
    </FeedbackPanel>

    <FeedbackPanel
      v-else-if="isError"
      title="Couldn't load product options"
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

    <EditDraftTransferForm
      v-else-if="products"
      :transfer="transfer"
      :products="products"
      @saved="editing = false"
      @cancel="editing = false"
    />

    <button
      v-if="isPending || isError"
      type="button"
      class="min-h-11 rounded-lg border border-border bg-card px-4"
      @click="editing = false"
    >
      Close editor
    </button>
  </section>
</template>
