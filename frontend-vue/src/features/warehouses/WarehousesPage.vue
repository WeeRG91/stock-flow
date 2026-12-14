<script setup lang="ts">
import StatusBadge from "@/components/StatusBadge.vue";
import PageHeader from "../../components/PageHeader.vue";
import { RouterLink } from "vue-router";
import FeedbackPanel from "@/components/FeedbackPanel.vue";
import { useWarehouses } from "./useWarehouses.ts";

const {
  data: warehouses,
  isPending,
  isError,
  isFetching,
  error,
  refetch,
} = useWarehouses();
</script>

<template>
  <div class="space-y-6">
    <PageHeader
      title="Warehouses"
      description="NovaTrade's warehouse locations."
    />

    <FeedbackPanel v-if="isPending" title="Loading warehouses" role="status">
      <p>Fetching the warehouses…</p>
    </FeedbackPanel>

    <FeedbackPanel
      v-else-if="isError"
      title="Couldn't load warehouses"
      role="alert"
    >
      <p>{{ error?.message ?? "Check your connection and try again." }}</p>

      <button
        type="button"
        :disabled="isFetching"
        class="min-h-11 rounded-lg border border-border px-4 text-foreground disabled:opacity-60"
        @click="refetch()"
      >
        {{ isFetching ? "Retrying…" : "Try again" }}
      </button>
    </FeedbackPanel>

    <FeedbackPanel v-else-if="!warehouses?.length" title="No warehouses yet">
      <p>No warehouses are available.</p>
    </FeedbackPanel>

    <section
      v-else
      class="overflow-hidden rounded-xl border border-border bg-card"
    >
      <div
        class="flex items-center justify-between border-b border-border px-6 py-5"
      >
        <h2 class="font-semibold">Warehouse locations</h2>
        <span
          class="rounded-full bg-muted px-3 py-1 text-xs text-muted-foreground"
        >
          {{ warehouses.length }} warehouses
        </span>
      </div>

      <div class="overflow-x-auto">
        <table class="w-full min-w-160 text-left text-sm">
          <caption class="sr-only">
            Warehouse locations
          </caption>

          <thead class="border-b border-border bg-muted text-muted-foreground">
            <tr>
              <th scope="col" class="px-6 py-3">Code</th>
              <th scope="col" class="px-6 py-3">Name</th>
              <th scope="col" class="px-6 py-3">Location</th>
              <th scope="col" class="px-6 py-3">Status</th>
            </tr>
          </thead>

          <tbody class="divide-y divide-border">
            <tr
              v-for="warehouse in warehouses"
              :key="warehouse.id"
              class="hover:bg-muted/50"
            >
              <td
                class="whitespace-nowrap px-6 py-4 font-mono text-xs text-muted-foreground"
              >
                {{ warehouse.code }}
              </td>
              <td class="px-6 py-4 font-medium">
                <RouterLink
                  :to="{
                    name: 'warehouse-details',
                    params: { id: warehouse.id },
                  }"
                  class="inline-flex min-h-11 items-center rounded-sm underline underline-offset-4"
                >
                  {{ warehouse.name }}
                </RouterLink>
              </td>
              <td class="max-w-80 px-6 py-4 text-muted-foreground">
                {{ warehouse.location }}
              </td>
              <td class="px-6 py-4">
                <StatusBadge :is-active="warehouse.isActive" />
              </td>
            </tr>
          </tbody>
        </table>
      </div>
    </section>
  </div>
</template>
