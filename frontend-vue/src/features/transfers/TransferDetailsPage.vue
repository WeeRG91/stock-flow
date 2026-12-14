<script setup lang="ts">
import { computed } from "vue";
import { RouterLink, useRoute } from "vue-router";
import PageHeader from "@/components/PageHeader.vue";
import FeedbackPanel from "@/components/FeedbackPanel.vue";
import { ApiError } from "@/lib/ApiError";
import { useTransfer } from "./useTransfer";
import { transferStatusLabels } from "./transferStatus";
import TransferLines from "./TransferLines.vue";
import { usePermissions } from "../auth/usePermissions.ts";
import EditDraftTransferSection from "./EditDraftTransferSection.vue";
import DispatchTransferButton from "./DispatchTransferButton.vue";
import CancelDraftTransferButton from "./CancelDraftTransferButton.vue";
import ReceiveTransferForm from "./ReceiveTransferForm.vue";
import TransferReceiptHistory from "./TransferReceiptHistory.vue";

const route = useRoute();
const { can } = usePermissions();

const transferId = computed(() => {
  const id = route.params.id;
  return typeof id === "string" ? id : "";
});

const {
  data: transfer,
  isPending,
  isError,
  isFetching,
  error,
  refetch,
} = useTransfer(transferId);

const isNotFound = computed(
  () => error.value instanceof ApiError && error.value.status === 404,
);
</script>

<template>
  <div class="space-y-6">
    <PageHeader
      title="Transfer details"
      description="Review the route, status, and quantities for this transfer."
    />

    <RouterLink
      to="/transfers"
      class="inline-flex min-h-11 items-center rounded-lg text-sm font-medium underline underline-offset-4"
    >
      Back to warehouse transfers
    </RouterLink>

    <FeedbackPanel
      v-if="!transferId"
      title="Missing transfer identifier"
      role="alert"
    >
      <p>Open a transfer from the warehouse transfers list.</p>
    </FeedbackPanel>

    <FeedbackPanel v-else-if="isPending" title="Loading transfer" role="status">
      <p>Fetching transfer details.</p>
    </FeedbackPanel>

    <FeedbackPanel
      v-else-if="isError"
      :title="isNotFound ? 'Transfer not found' : `Couldn't load transfer`"
      role="alert"
    >
      <p>
        {{
          isNotFound
            ? "Choose another transfer from the list."
            : (error?.message ?? "Check your connection and try again.")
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

    <template v-else-if="transfer">
      <dl
        class="grid gap-4 rounded-xl border border-border bg-card p-6 sm:grid-cols-3"
      >
        <div>
          <dt class="text-sm text-muted-foreground">Source warehouse</dt>
          <dd class="font-medium wrap-anywhere">
            {{ transfer.sourceWarehouseName }}
          </dd>
          <dd class="text-sm text-muted-foreground">
            {{ transfer.sourceWarehouseCode }}
          </dd>
        </div>

        <div>
          <dt class="text-sm text-muted-foreground">Destination warehouse</dt>
          <dd class="font-medium wrap-anywhere">
            {{ transfer.destinationWarehouseName }}
          </dd>
          <dd class="text-sm text-muted-foreground">
            {{ transfer.destinationWarehouseCode }}
          </dd>
        </div>

        <div>
          <dt class="text-sm text-muted-foreground">Status</dt>
          <dd class="font-medium">
            {{ transferStatusLabels[transfer.status] }}
          </dd>
        </div>
      </dl>

      <TransferLines :lines="transfer.lines" />

      <ReceiveTransferForm
        v-if="can('Transfers.Receive') && [2, 3, 4].includes(transfer.status)"
        :key="`receive-${transfer.id}`"
        :transfer="transfer"
      />

      <TransferReceiptHistory
        :key="`history-${transfer.id}`"
        :transfer="transfer"
      />

      <div
        v-if="transfer.status === 1"
        class="flex flex-wrap items-start gap-3"
      >
        <EditDraftTransferSection
          v-if="can('Transfers.Manage')"
          :key="transfer.id"
          :transfer="transfer"
        />

        <CancelDraftTransferButton
          v-if="can('Transfers.Manage')"
          :key="`cancel-${transfer.id}`"
          :transfer="transfer"
        />

        <DispatchTransferButton
          v-if="can('Transfers.Dispatch')"
          :key="`dispatch-${transfer.id}`"
          :transfer="transfer"
        />
      </div>
    </template>
  </div>
</template>
