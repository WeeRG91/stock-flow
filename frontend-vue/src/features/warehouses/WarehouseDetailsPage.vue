<script setup lang="ts">
import { computed } from "vue";
import { RouterLink, useRoute } from "vue-router";
import PageHeader from "../../components/PageHeader.vue";
import { ApiError } from "../../lib/ApiError";
import StatusBadge from "@/components/StatusBadge.vue";
import FeedbackPanel from "@/components/FeedbackPanel.vue";
import { useWarehouse } from "./useWarehouse.ts";
import { usePermissions } from "../auth/usePermissions.ts";
import FilteredInventoryBalances from "../inventory/FilteredInventoryBalances.vue";

const route = useRoute();
const { can } = usePermissions();

const warehouseId = computed(() => {
  const id = route.params.id;
  return typeof id === "string" ? id : "";
});

const {
  data: warehouse,
  isPending,
  isError,
  isFetching,
  error,
  refetch,
} = useWarehouse(warehouseId);

const isNotFound = computed(
  () => error.value instanceof ApiError && error.value.status === 404,
);
</script>

<template>
  <div class="space-y-6">
    <PageHeader
      title="Warehouse details"
      description="View warehouse information."
    />

    <RouterLink
      to="/warehouses"
      class="inline-flex min-h-11 items-center rounded-lg text-sm font-medium underline underline-offset-4"
    >
      Back to warehouses
    </RouterLink>

    <FeedbackPanel
      v-if="!warehouseId"
      title="Missing warehouse identifier"
      role="alert"
    >
      <p>A warehouse identifier is required.</p>
    </FeedbackPanel>

    <FeedbackPanel
      v-else-if="isPending"
      title="Loading warehouse"
      role="status"
    >
      <p>Fetching warehouse information…</p>
    </FeedbackPanel>

    <FeedbackPanel
      v-else-if="isError"
      :title="isNotFound ? 'Warehouse not found' : `Couldn't load warehouse`"
      role="alert"
    >
      <p>
        {{
          isNotFound
            ? "Return to the warehouse list to select another warehouse."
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

    <template v-else-if="warehouse">
      <section
        aria-labelledby="warehouse-heading"
        class="space-y-4 rounded-xl border border-border bg-card p-6 shadow-sm"
      >
        <div class="flex flex-wrap items-start justify-between gap-3">
          <div class="min-w-0">
            <h2
              id="warehouse-heading"
              class="text-lg font-semibold wrap-break-word"
            >
              {{ warehouse.name }}
            </h2>
            <p class="mt-1 font-mono text-sm text-muted-foreground">
              {{ warehouse.code }}
            </p>
          </div>

          <StatusBadge :is-active="warehouse.isActive" />
        </div>

        <dl>
          <dt class="text-xs font-medium text-muted-foreground">Location</dt>
          <dd class="mt-1 text-sm wrap-break-word">
            {{ warehouse.location }}
          </dd>
        </dl>
      </section>

      <FilteredInventoryBalances
        v-if="can('Inventory.Read')"
        :key="warehouse.id"
        :filters="{ warehouseId: warehouse.id }"
      />
    </template>
  </div>
</template>
