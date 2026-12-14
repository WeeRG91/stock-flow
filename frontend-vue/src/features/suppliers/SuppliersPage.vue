<script setup lang="ts">
import { computed, ref, watch } from "vue";
import PageHeader from "@/components/PageHeader.vue";
import FeedbackPanel from "@/components/FeedbackPanel.vue";
import SuppliersTable from "./SuppliersTable.vue";
import { useSuppliers } from "./useSuppliers";
import type { GetSuppliersParameters } from "./api";
import { usePermissions } from "../auth/usePermissions.ts";
import CreateSupplierForm from "./CreateSupplierForm.vue";

const { can } = usePermissions();

const searchInput = ref("");
const search = ref("");
const status = ref<"all" | "active" | "inactive">("all");
const pageNumber = ref(1);
const pageSize = ref(20);

const parameters = computed<GetSuppliersParameters>(() => ({
  pageNumber: pageNumber.value,
  pageSize: pageSize.value,
  search: search.value,
  isActive: status.value === "all" ? undefined : status.value === "active",
}));

const { data, isPending, isError, isFetching, error, refetch } =
  useSuppliers(parameters);

const totalPages = computed(() =>
  Math.max(1, Math.ceil((data.value?.totalCount ?? 0) / pageSize.value)),
);

watch(
  [status, pageSize],
  () => {
    pageNumber.value = 1;
  },
  { flush: "sync" },
);

function applySearch() {
  pageNumber.value = 1;
  search.value = searchInput.value.trim();
}

const inputClass =
  "min-h-11 w-full rounded-lg border border-border bg-card px-3 text-sm " +
  "focus-visible:outline-2 focus-visible:outline-primary";
</script>

<template>
  <div class="space-y-6">
    <PageHeader
      title="Suppliers"
      description="Manage NovaTrade's suppliers and contact information."
    />

    <CreateSupplierForm v-if="can('Suppliers.Manage')" />

    <form
      class="grid gap-5 rounded-xl border border-border bg-card p-6 shadow-sm sm:grid-cols-2 xl:grid-cols-[minmax(0,1fr)_10rem_9rem_auto] xl:items-end"
      @submit.prevent="applySearch"
    >
      <div class="min-w-0 space-y-2">
        <label for="supplier-search" class="block text-sm font-medium">
          Search by name or code
        </label>
        <input
          id="supplier-search"
          v-model="searchInput"
          type="search"
          placeholder="For example, office"
          :class="inputClass"
        />
      </div>

      <div class="min-w-0 space-y-2">
        <label for="supplier-status" class="block text-sm font-medium">
          Status
        </label>
        <select id="supplier-status" v-model="status" :class="inputClass">
          <option value="all">All suppliers</option>
          <option value="active">Active</option>
          <option value="inactive">Inactive</option>
        </select>
      </div>

      <div class="min-w-0 space-y-2">
        <label for="supplier-page-size" class="block text-sm font-medium">
          Rows per page
        </label>
        <select
          id="supplier-page-size"
          v-model.number="pageSize"
          :class="inputClass"
        >
          <option :value="5">5</option>
          <option :value="10">10</option>
          <option :value="20">20</option>
          <option :value="50">50</option>
        </select>
      </div>

      <button
        type="submit"
        class="min-h-11 rounded-lg bg-primary px-4 font-semibold text-primary-foreground"
      >
        Search
      </button>
    </form>

    <FeedbackPanel v-if="isPending" title="Loading suppliers" role="status">
      <p>Fetching the supplier directory…</p>
    </FeedbackPanel>

    <FeedbackPanel
      v-else-if="isError"
      title="Couldn't load suppliers"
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

    <template v-else-if="data">
      <FeedbackPanel v-if="data.items.length === 0" title="No suppliers found">
        <p>
          Try another search, change the status filter, or return to an earlier
          page.
        </p>
      </FeedbackPanel>

      <div v-else class="space-y-3">
        <p class="text-sm text-muted-foreground">
          Showing {{ data.items.length }} of {{ data.totalCount }} suppliers.
        </p>

        <SuppliersTable :suppliers="data.items" />
      </div>

      <nav
        aria-label="Supplier pagination"
        class="flex flex-wrap items-center justify-between gap-4 rounded-xl border border-border bg-card px-5 py-4"
      >
        <p role="status" class="text-sm text-muted-foreground">
          Page {{ pageNumber }} of {{ totalPages }}
        </p>

        <div class="flex gap-2">
          <button
            type="button"
            :disabled="pageNumber <= 1 || isFetching"
            class="min-h-11 rounded-lg border border-border px-4 disabled:opacity-60"
            @click="pageNumber--"
          >
            Previous
          </button>

          <button
            type="button"
            :disabled="pageNumber >= totalPages || isFetching"
            class="min-h-11 rounded-lg border border-border px-4 disabled:opacity-60"
            @click="pageNumber++"
          >
            Next
          </button>
        </div>
      </nav>
    </template>
  </div>
</template>
