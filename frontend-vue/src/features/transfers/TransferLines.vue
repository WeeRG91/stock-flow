<script setup lang="ts">
import { useId } from "vue";
import FeedbackPanel from "@/components/FeedbackPanel.vue";
import type { TransferLineDto } from "@/types/api";

defineProps<{
  lines: readonly TransferLineDto[];
}>();

const headingId = useId();

const quantityColumns = [
  { key: "quantity", label: "Planned" },
  { key: "dispatchedQuantity", label: "Dispatched" },
  { key: "receivedQuantity", label: "Received" },
  { key: "inTransitQuantity", label: "In transit" },
] as const;
</script>

<template>
  <FeedbackPanel v-if="lines.length === 0" title="No product lines">
    <p>Add products to this draft before dispatching it.</p>
  </FeedbackPanel>

  <section v-else :aria-labelledby="headingId" class="space-y-3">
    <h2 :id="headingId" class="text-lg font-semibold">Product quantities</h2>

    <div
      role="region"
      aria-label="Transfer product quantities"
      tabindex="0"
      class="overflow-x-auto rounded-xl border border-border bg-card focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary"
    >
      <table class="w-full min-w-160 text-sm">
        <caption class="sr-only">
          Planned, dispatched, received, and in-transit quantities by product
        </caption>

        <thead class="border-b border-border bg-muted/50">
          <tr>
            <th scope="col" class="px-4 py-3 text-left">Product</th>

            <th
              v-for="column in quantityColumns"
              :key="column.key"
              scope="col"
              class="whitespace-nowrap px-4 py-3 text-right"
            >
              {{ column.label }}
            </th>
          </tr>
        </thead>

        <tbody class="divide-y divide-border">
          <tr v-for="line in lines" :key="line.id">
            <th scope="row" class="px-4 py-3 text-left font-medium">
              <p>{{ line.productName }}</p>
              <p class="text-xs font-normal text-muted-foreground">
                {{ line.productSku }}
              </p>
            </th>

            <td
              v-for="column in quantityColumns"
              :key="column.key"
              class="px-4 py-3 text-right tabular-nums"
            >
              {{ line[column.key] }}
            </td>
          </tr>
        </tbody>
      </table>
    </div>
  </section>
</template>
