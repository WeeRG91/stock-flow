<script setup lang="ts">
import StatusBadge from "@/components/StatusBadge.vue";
import type { SupplierDto } from "@/types/api";

defineProps<{
  suppliers: readonly SupplierDto[];
}>();
</script>

<template>
  <section class="overflow-hidden rounded-xl border border-border bg-card">
    <div class="border-b border-border px-6 py-5">
      <h2 class="font-semibold">Supplier directory</h2>
      <p class="mt-1 text-sm text-muted-foreground">
        Supplier contact information and account status.
      </p>
    </div>

    <div
      role="region"
      aria-label="Supplier directory table"
      tabindex="0"
      class="overflow-x-auto focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary"
    >
      <table class="w-full min-w-180 text-left text-sm">
        <caption class="sr-only">
          Supplier directory
        </caption>

        <thead
          class="border-b border-border bg-muted/50 text-xs text-muted-foreground"
        >
          <tr>
            <th scope="col" class="px-6 py-3 font-medium">Code</th>
            <th scope="col" class="px-6 py-3 font-medium">Name</th>
            <th scope="col" class="px-6 py-3 font-medium">Email</th>
            <th scope="col" class="px-6 py-3 font-medium">Phone</th>
            <th scope="col" class="px-6 py-3 font-medium">Status</th>
          </tr>
        </thead>

        <tbody class="divide-y divide-border">
          <tr
            v-for="supplier in suppliers"
            :key="supplier.id"
            class="hover:bg-muted/30"
          >
            <td
              class="whitespace-nowrap px-6 py-4 font-mono text-xs font-semibold"
            >
              <RouterLink
                :to="{ name: 'supplier-details', params: { id: supplier.id } }"
                class="inline-flex min-h-11 items-center rounded-sm underline underline-offset-4 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary"
              >
                {{ supplier.code }}
              </RouterLink>
            </td>

            <td class="px-6 py-4 font-medium">
              {{ supplier.name }}
            </td>

            <td class="px-6 py-4 text-muted-foreground wrap-break-word">
              {{ supplier.contactEmail }}
            </td>

            <td class="whitespace-nowrap px-6 py-4 text-muted-foreground">
              {{ supplier.phoneNumber ?? "Not provided" }}
            </td>

            <td class="px-6 py-4">
              <StatusBadge :is-active="supplier.isActive" />
            </td>
          </tr>
        </tbody>
      </table>
    </div>
  </section>
</template>
