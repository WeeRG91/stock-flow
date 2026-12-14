<script setup lang="ts">
import { computed } from 'vue'
import type { PurchaseOrderDetailsDto } from '@/types/api'

const props = defineProps<{
  order: PurchaseOrderDetailsDto
}>()

const currency = computed(() =>
  new Intl.NumberFormat(undefined, {
    style: 'currency',
    currency: props.order.currency,
  }),
)
</script>

<template>
  <section class="space-y-4 rounded-xl border border-border bg-card p-6">
    <h2 class="font-semibold">Order lines</h2>

    <p v-if="order.lines.length === 0" class="text-sm text-muted-foreground">
      No lines added yet.
    </p>

    <ul v-else class="divide-y divide-border">
      <li
        v-for="line in order.lines"
        :key="line.id"
        class="flex flex-wrap items-start justify-between gap-2 py-3"
      >
        <div>
          <p class="font-medium">{{ line.productName }}</p>
          <p class="text-sm text-muted-foreground">
            {{ line.productSku }} · {{ line.orderedQuantity }} ×
            {{ currency.format(line.unitPrice) }}
          </p>
          <p class="text-sm text-muted-foreground">
            {{ line.receivedQuantity }} received ·
            {{ line.remainingQuantity }} remaining
          </p>
        </div>

        <p class="font-medium">
          {{ currency.format(line.lineTotal) }}
        </p>
      </li>
    </ul>

    <p class="border-t border-border pt-4 text-right font-semibold">
      Order total {{ currency.format(order.totalAmount) }}
    </p>
  </section>
</template>