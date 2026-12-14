<script setup lang="ts">
import { computed } from "vue";
import { RouterLink, useRoute } from "vue-router";
import PageHeader from "../../components/PageHeader.vue";
import { ApiError } from "../../lib/ApiError";
import { useProduct } from "./useProduct";
import StatusBadge from "@/components/StatusBadge.vue";
import FeedbackPanel from "@/components/FeedbackPanel.vue";
import { usePermissions } from "../auth/usePermissions.ts";
import FilteredInventoryBalances from "../inventory/FilteredInventoryBalances.vue";

const route = useRoute();
const { can } = usePermissions();

const productId = computed(() => {
  const id = route.params.id;
  return typeof id === "string" ? id : "";
});

const {
  data: product,
  isPending,
  isError,
  isFetching,
  error,
  refetch,
} = useProduct(productId);

const isNotFound = computed(
  () => error.value instanceof ApiError && error.value.status === 404,
);
</script>

<template>
  <div class="space-y-6">
    <PageHeader
      title="Product details"
      description="View product information."
    />

    <RouterLink
      to="/products"
      class="inline-flex min-h-11 items-center rounded-lg text-sm font-medium underline underline-offset-4"
    >
      Back to products
    </RouterLink>

    <FeedbackPanel
      v-if="!productId"
      title="Missing product identifier"
      role="alert"
    >
      <p>A product identifier is required.</p>
    </FeedbackPanel>

    <FeedbackPanel v-else-if="isPending" title="Loading product" role="status">
      <p>Fetching product information…</p>
    </FeedbackPanel>

    <FeedbackPanel
      v-else-if="isError"
      :title="isNotFound ? 'Product not found' : `Couldn't load product`"
      role="alert"
    >
      <p>
        {{
          isNotFound
            ? "Return to the product catalog to select another product."
            : error?.message
        }}
      </p>

      <button
        v-if="!isNotFound"
        type="button"
        :disabled="isFetching"
        class="min-h-11 rounded-lg border border-border px-4 text-foreground disabled:opacity-60"
        @click="refetch()"
      >
        {{ isFetching ? "Retrying…" : "Try again" }}
      </button>
    </FeedbackPanel>

    <template v-else-if="product">
      <section
        aria-labelledby="product-heading"
        class="space-y-4 rounded-xl border border-border bg-card p-6 shadow-sm"
      >
        <div class="flex flex-wrap items-start justify-between gap-3">
          <div class="min-w-0">
            <h2
              id="product-heading"
              class="text-lg font-semibold wrap-break-word"
            >
              {{ product.name }}
            </h2>
            <p class="mt-1 font-mono text-sm text-muted-foreground">
              {{ product.sku }}
            </p>
          </div>

          <StatusBadge :is-active="product.isActive" />
        </div>

        <p class="text-sm leading-6 text-muted-foreground wrap-break-word">
          {{ product.description ?? "No description available." }}
        </p>
      </section>

      <FilteredInventoryBalances
        v-if="can('Inventory.Read')"
        :key="product.id"
        :filters="{ productId: product.id }"
      />
    </template>
  </div>
</template>
