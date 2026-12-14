<script setup lang="ts">
import type { InventoryBalanceDto } from '@/types/api'

defineProps<{
  items: readonly InventoryBalanceDto[]
}>()

const quantityColumns = [
  { key: 'quantityOnHand', label: 'On hand' },
  { key: 'quantityReserved', label: 'Reserved' },
  { key: 'quantityAvailable', label: 'Available' },
] as const
</script>

<template>
  <section class="overflow-hidden rounded-xl border border-border bg-card">
    <div class="border-b border-border px-6 py-5">
      <h2 class="font-semibold">Stock balances</h2>
      <p class="mt-1 text-sm text-muted-foreground">
        Current quantities by product and warehouse.
      </p>
    </div>

    <div
      role="region"
      aria-label="Stock balances table"
      tabindex="0"
      class="overflow-x-auto focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary"
    >
      <table class="w-full min-w-200 text-left text-sm">
        <caption class="sr-only">Inventory balances</caption>

        <thead
          class="border-b border-border bg-muted/50 text-xs text-muted-foreground"
        >
          <tr>
            <th scope="col" class="px-6 py-3 font-medium">SKU</th>
            <th scope="col" class="px-6 py-3 font-medium">Product</th>
            <th scope="col" class="px-6 py-3 font-medium">Warehouse</th>

            <th
              v-for="column in quantityColumns"
              :key="column.key"
              scope="col"
              class="whitespace-nowrap px-6 py-3 text-right font-medium"
            >
              {{ column.label }}
            </th>
          </tr>
        </thead>

        <tbody class="divide-y divide-border">
          <tr
            v-for="item in items"
            :key="item.inventoryId"
            class="hover:bg-muted/30"
          >
            <td
              class="whitespace-nowrap px-6 py-4 font-mono text-xs text-muted-foreground"
            >
              {{ item.sku }}
            </td>

            <td class="px-6 py-4 font-medium">
              {{ item.productName }}
            </td>

            <td class="px-6 py-4">
              <p>{{ item.warehouseName }}</p>
              <p class="mt-1 font-mono text-xs text-muted-foreground">
                {{ item.warehouseCode }}
              </p>
            </td>

            <td
              v-for="column in quantityColumns"
              :key="column.key"
              class="px-6 py-4 text-right"
            >
              <span
                class="inline-flex min-w-12 justify-center rounded-lg bg-muted px-3 py-1.5 font-semibold tabular-nums"
              >
                {{ item[column.key] }}
              </span>
            </td>
          </tr>
        </tbody>
      </table>
    </div>
  </section>
</template>