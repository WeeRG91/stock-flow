<script setup lang="ts">
import { computed, ref, watch } from "vue";
import PageHeader from "@/components/PageHeader.vue";
import FeedbackPanel from "@/components/FeedbackPanel.vue";
import type { TransferStatus } from "@/types/api.ts";
import type { GetTransfersParameters } from "./api.ts";
import { useTransfers } from "./useTransfers.ts";
import { transferStatusLabels } from "./transferStatus.ts";
import { usePermissions } from "../auth/usePermissions.ts";
import CreateTransferSection from "./CreateTransferSection.vue";

const { can } = usePermissions();

const searchInput = ref("");
const search = ref("");
const status = ref<TransferStatus | "">("");
const pageNumber = ref(1);
const pageSize = 20;

const statusOptions: TransferStatus[] = [1, 2, 3, 4, 5];

const parameters = computed<GetTransfersParameters>(() => ({
  pageNumber: pageNumber.value,
  pageSize,
  search: search.value || undefined,
  status: status.value === "" ? undefined : status.value,
}));

const { data, isPending, isError, isSuccess, isFetching, error, refetch } =
  useTransfers(parameters);

const totalPages = computed(() =>
  Math.max(
    1,
    Math.ceil(
      (data.value?.totalCount ?? 0) / (data.value?.pageSize ?? pageSize),
    ),
  ),
);

const emptyTitle = computed(() => {
  if ((data.value?.totalCount ?? 0) > 0) return "No transfers on this page";
  if (search.value || status.value !== "")
    return "No transfers match your filters";
  return "No transfers yet";
});

const emptyMessage = computed(() => {
  if ((data.value?.totalCount ?? 0) > 0) {
    return "Go to a previous page to see available transfers.";
  }

  return search.value || status.value !== ""
    ? "Try another search or status."
    : "New transfers will appear here.";
});

watch(
  status,
  () => {
    pageNumber.value = 1;
  },
  { flush: "sync" },
);

function applySearch() {
  pageNumber.value = 1;
  search.value = searchInput.value.trim();
}

const dateFormat = new Intl.DateTimeFormat(undefined, {
  dateStyle: "medium",
  timeStyle: "short",
  timeZone: "Europe/Luxembourg",
});

function formatDate(value: string) {
  return dateFormat.format(new Date(value));
}

const inputClass =
  "min-h-11 w-full min-w-0 rounded-lg border border-border bg-card px-3 text-sm " +
  "focus-visible:outline-2 focus-visible:outline-primary";
</script>

<template>
  <div class="space-y-6">
    <PageHeader
      title="Warehouse transfers"
      description="Review stock transfers between NovaTrade’s warehouses."
    />

    <CreateTransferSection v-if="can('Transfers.Manage')" />

    <div class="grid gap-4 sm:grid-cols-[minmax(0,22rem)_12rem] sm:items-end">
      <form
        role="search"
        aria-label="Search warehouse transfers"
        class="min-w-0 space-y-2"
        @submit.prevent="applySearch"
      >
        <label for="transfer-search" class="block text-sm font-medium">
          Warehouse code or name
        </label>

        <div class="flex flex-col gap-2 sm:flex-row">
          <input
            id="transfer-search"
            v-model="searchInput"
            type="search"
            :class="inputClass"
          />

          <button
            type="submit"
            class="min-h-11 rounded-lg bg-primary px-4 font-semibold text-primary-foreground"
          >
            Search
          </button>
        </div>
      </form>

      <div class="space-y-2">
        <label for="transfer-status" class="block text-sm font-medium">
          Status
        </label>

        <select id="transfer-status" v-model="status" :class="inputClass">
          <option value="">All statuses</option>
          <option v-for="value in statusOptions" :key="value" :value="value">
            {{ transferStatusLabels[value] }}
          </option>
        </select>
      </div>
    </div>

    <FeedbackPanel v-if="isPending" title="Loading transfers" role="status">
      <p>Fetching page {{ pageNumber }}.</p>
    </FeedbackPanel>

    <FeedbackPanel
      v-else-if="isError"
      title="Couldn't load transfers"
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
      <FeedbackPanel v-if="data.items.length === 0" :title="emptyTitle">
        <p>{{ emptyMessage }}</p>
      </FeedbackPanel>

      <ul
        v-else
        aria-label="Warehouse transfers"
        class="divide-y divide-border rounded-xl border border-border bg-card"
      >
        <li
          v-for="transfer in data.items"
          :key="transfer.id"
          class="space-y-2 px-6 py-4"
        >
          <div class="flex flex-wrap items-start justify-between gap-3">
            <RouterLink
              :to="{ name: 'transfer-details', params: { id: transfer.id } }"
              class="min-w-0 rounded-sm font-medium underline underline-offset-4 wrap-anywhere focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary"
            >
              {{ transfer.sourceWarehouseName }}
              →
              {{ transfer.destinationWarehouseName }}
            </RouterLink>

            <span
              class="shrink-0 rounded-full bg-muted px-3 py-1 text-xs font-medium"
            >
              {{ transferStatusLabels[transfer.status] }}
            </span>
          </div>

          <p class="text-sm text-muted-foreground">
            {{ transfer.sourceWarehouseCode }}
            →
            {{ transfer.destinationWarehouseCode }}
            · {{ transfer.lineCount }} product lines
          </p>

          <p class="text-sm text-muted-foreground">
            Created
            <time :datetime="transfer.createdAt">
              {{ formatDate(transfer.createdAt) }}
            </time>
          </p>

          <p
            v-if="transfer.dispatchedAt !== null"
            class="text-sm text-muted-foreground"
          >
            Dispatched
            <time :datetime="transfer.dispatchedAt">
              {{ formatDate(transfer.dispatchedAt) }}
            </time>
          </p>
        </li>
      </ul>
    </template>

    <nav
      v-if="isSuccess || pageNumber > 1"
      aria-label="Transfer pagination"
      class="flex flex-wrap items-center justify-between gap-3"
    >
      <p role="status" class="text-sm text-muted-foreground">
        Page {{ pageNumber }}
        <template v-if="data">
          of {{ totalPages }} · {{ data.totalCount }} total transfers
        </template>
      </p>

      <div class="flex gap-2">
        <button
          type="button"
          :disabled="pageNumber <= 1 || isFetching"
          class="min-h-11 rounded-lg border border-border bg-card px-4 disabled:opacity-60"
          @click="pageNumber--"
        >
          Previous
        </button>

        <button
          type="button"
          :disabled="!isSuccess || pageNumber >= totalPages || isFetching"
          class="min-h-11 rounded-lg border border-border bg-card px-4 disabled:opacity-60"
          @click="pageNumber++"
        >
          Next
        </button>
      </div>
    </nav>
  </div>
</template>
