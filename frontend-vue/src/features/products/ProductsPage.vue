<script setup lang="ts">
import StatusBadge from "@/components/StatusBadge.vue";
import PageHeader from "../../components/PageHeader.vue";
import { useProducts } from "./useProducts";
import { RouterLink } from "vue-router";
import FeedbackPanel from "@/components/FeedbackPanel.vue";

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
  <div class="space-y-6">
    <PageHeader title="Products" description="NovaTrade's product catalog." />

    <FeedbackPanel v-if="isPending" title="Loading products" role="status">
      <p>Fetching the product catalog…</p>
    </FeedbackPanel>

    <FeedbackPanel
      v-else-if="isError"
      title="Couldn't load products"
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

    <FeedbackPanel v-else-if="!products?.length" title="No products yet">
      <p>No products are available in the catalog.</p>
    </FeedbackPanel>

    <section
      v-else
      class="overflow-hidden rounded-xl border border-border bg-card"
    >
      <div
        class="flex items-center justify-between border-b border-border px-6 py-5"
      >
        <h2 class="font-semibold">Product catalog</h2>
        <span
          class="rounded-full bg-muted px-3 py-1 text-xs text-muted-foreground"
        >
          {{ products.length }} products
        </span>
      </div>

      <div class="overflow-x-auto">
        <table class="w-full min-w-160 text-left text-sm">
          <caption class="sr-only">
            Product catalog
          </caption>

          <thead class="border-b border-border bg-muted text-muted-foreground">
            <tr>
              <th scope="col" class="px-6 py-3">SKU</th>
              <th scope="col" class="px-6 py-3">Name</th>
              <th scope="col" class="px-6 py-3">Description</th>
              <th scope="col" class="px-6 py-3">Status</th>
            </tr>
          </thead>

          <tbody class="divide-y divide-border">
            <tr
              v-for="product in products"
              :key="product.id"
              class="hover:bg-muted/50"
            >
              <td
                class="whitespace-nowrap px-6 py-4 font-mono text-xs text-muted-foreground"
              >
                {{ product.sku }}
              </td>
              <td class="px-6 py-4 font-medium">
                <RouterLink
                  :to="{ name: 'product-details', params: { id: product.id } }"
                  class="inline-flex min-h-11 items-center rounded-sm underline underline-offset-4"
                >
                  {{ product.name }}
                </RouterLink>
              </td>
              <td class="max-w-80 px-6 py-4 text-muted-foreground">
                {{ product.description ?? "No description" }}
              </td>
              <td class="px-6 py-4">
                <StatusBadge :is-active="product.isActive" />
              </td>
            </tr>
          </tbody>
        </table>
      </div>
    </section>
  </div>
</template>
