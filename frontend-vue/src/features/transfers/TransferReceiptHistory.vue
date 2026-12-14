<script setup lang="ts">
import { computed, useId } from "vue";
import FeedbackPanel from "@/components/FeedbackPanel.vue";
import type { TransferDetailsDto } from "@/types/api";
import { useTransferReceiptHistory } from "./useTransferReceiptHistory";

const props = defineProps<{
  transfer: TransferDetailsDto;
}>();

const headingId = useId();

const {
  data: receipts,
  isPending,
  isError,
  isFetching,
  error,
  refetch,
} = useTransferReceiptHistory(props.transfer.id);

const transferLines = computed(
  () => new Map(props.transfer.lines.map((line) => [line.id, line])),
);

function lineLabel(lineId: string) {
  const line = transferLines.value.get(lineId);

  return line
    ? `${line.productName} (${line.productSku})`
    : `Transfer line ${lineId}`;
}

const dateTimeFormat = new Intl.DateTimeFormat(undefined, {
  dateStyle: "medium",
  timeStyle: "short",
  timeZone: "Europe/Luxembourg",
});

function formatDateTime(value: string) {
  return dateTimeFormat.format(new Date(value));
}
</script>

<template>
  <section
    :aria-labelledby="headingId"
    class="space-y-4 rounded-xl border border-border bg-card p-6"
  >
    <h2 :id="headingId" class="font-semibold">Receipt history</h2>

    <p v-if="isPending" role="status" class="text-sm text-muted-foreground">
      Loading receipts…
    </p>

    <FeedbackPanel
      v-else-if="isError"
      title="Couldn't load receipts"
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

    <template v-else-if="receipts">
      <p v-if="receipts.length === 0" class="text-sm text-muted-foreground">
        No receipts have been comfirmed.
      </p>

      <ol v-else class="space-y-3">
        <li
          v-for="receipt in receipts"
          :key="receipt.receiptId"
          class="space-y-2 rounded-lg border border-border p-4"
        >
          <p class="font-medium">
            <time :datetime="receipt.confirmedAt">
              {{ formatDateTime(receipt.confirmedAt) }}
            </time>
          </p>

          <p class="text-sm text-muted-foreground wrap-anywhere">
            Receipt {{ receipt.receiptId }}
          </p>

          <ul class="divide-y divide-border">
            <li
              v-for="line in receipt.lines"
              :key="line.transferLineId"
              class="flex flex-wrap items-baseline justify-between gap-x-4 gap-y-1 py-2 text-sm"
            >
              <span class="min-w-0 wrap-anywhere">
                {{ lineLabel(line.transferLineId) }}
              </span>

              <span class="whitespace-nowrap">
                {{ line.receivedQuantity }} received
              </span>
            </li>
          </ul>
        </li>
      </ol>
    </template>
  </section>
</template>
