<script setup lang="ts">
import FeedbackPanel from '@/components/FeedbackPanel.vue'
import { useProducts } from '@/features/products/useProducts'
import type { PurchaseOrderDetailsDto } from '@/types/api'
import EditDraftPurchaseOrderForm from './EditDraftPurchaseOrderForm.vue'

defineProps<{
  order: PurchaseOrderDetailsDto
}>()

const emit = defineEmits<{
  close: []
}>()

const { data: products, isPending, isError, isFetching, refetch } = useProducts()
</script>

<template>
  <section aria-label="Draft line editor" class="space-y-4">
    <button
      type="button"
      class="min-h-11 rounded-lg border border-border bg-card px-4"
      @click="emit('close')"
    >
      Close editor
    </button>

    <FeedbackPanel v-if="isPending" title="Loading products" role="status">
      <p>Fetching the product catalog.</p>
    </FeedbackPanel>

    <FeedbackPanel v-else-if="isError" title="Couldn't load products" role="alert">
      <button
        type="button"
        :disabled="isFetching"
        class="min-h-11 rounded-lg border border-border px-4 text-foreground"
        @click="refetch()"
      >
        Try again
      </button>
    </FeedbackPanel>

    <EditDraftPurchaseOrderForm
      v-else-if="products"
      :order="order"
      :products="products"
      @saved="emit('close')"
    />
  </section>
</template>