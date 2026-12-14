<script setup lang="ts">
import { computed } from "vue";
import { RouterLink, useRoute } from "vue-router";
import PageHeader from "@/components/PageHeader.vue";
import FeedbackPanel from "@/components/FeedbackPanel.vue";
import StatusBadge from "@/components/StatusBadge.vue";
import { ApiError } from "@/lib/ApiError";
import { useSupplier } from "./useSupplier";
import { usePermissions } from "../auth/usePermissions";
import UpdateSupplierForm from "./UpdateSupplierForm.vue";
import SupplierStatusControl from "./SupplierStatusControl.vue";

const route = useRoute();
const { can } = usePermissions();

const supplierId = computed(() => {
  const id = route.params.id;
  return typeof id === "string" ? id : "";
});

const {
  data: supplier,
  isPending,
  isError,
  isFetching,
  error,
  refetch,
} = useSupplier(supplierId);

const isNotFound = computed(
  () => error.value instanceof ApiError && error.value.status === 404,
);
</script>

<template>
  <div class="space-y-6">
    <PageHeader
      title="Supplier details"
      description="View supplier contact information and status."
    />

    <RouterLink
      to="/suppliers"
      class="inline-flex min-h-11 items-center rounded-lg text-sm font-medium underline underline-offset-4"
    >
      Back to suppliers
    </RouterLink>

    <FeedbackPanel
      v-if="!supplierId"
      title="Missing supplier identifier"
      role="alert"
    >
      <p>A supplier identifier is required.</p>
    </FeedbackPanel>

    <FeedbackPanel v-else-if="isPending" title="Loading supplier" role="status">
      <p>Fetching supplier contact information…</p>
    </FeedbackPanel>

    <FeedbackPanel
      v-else-if="isError"
      :title="isNotFound ? 'Supplier not found' : `Couldn't load supplier`"
      role="alert"
    >
      <p>
        {{
          isNotFound
            ? "This supplier could not be found. Return to the supplier directory to select another."
            : (error?.message ??
              "Couldn't load this supplier. Please try again.")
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

    <template v-else-if="supplier">
      <section
        aria-labelledby="supplier-heading"
        class="overflow-hidden rounded-xl border border-border bg-card shadow-sm"
      >
        <div
          class="flex flex-wrap items-center justify-between gap-3 border-b border-border px-6 py-5"
        >
          <div class="min-w-0">
            <h2 id="supplier-heading" class="font-semibold wrap-break-word">
              {{ supplier.name }}
            </h2>
            <p
              class="mt-1 font-mono text-xs text-muted-foreground wrap-break-word"
            >
              {{ supplier.code }}
            </p>
          </div>

          <StatusBadge :is-active="supplier.isActive" />
        </div>

        <dl class="grid gap-6 p-6 sm:grid-cols-2">
          <div class="min-w-0">
            <dt class="text-xs font-medium text-muted-foreground">
              Contact email
            </dt>
            <dd class="mt-2 text-sm font-medium wrap-break-word">
              {{ supplier.contactEmail }}
            </dd>
          </div>

          <div class="min-w-0">
            <dt class="text-xs font-medium text-muted-foreground">
              Phone number
            </dt>
            <dd class="mt-2 text-sm font-medium wrap-break-word">
              {{ supplier.phoneNumber ?? "Not provided" }}
            </dd>
          </div>
        </dl>
      </section>

      <SupplierStatusControl
        v-if="can('Suppliers.Manage')"
        :key="`status-${supplier.id}`"
        :supplier="supplier"
      />

      <UpdateSupplierForm
        v-if="can('Suppliers.Manage')"
        :key="supplier.id"
        :supplier="supplier"
      />
    </template>
  </div>
</template>
