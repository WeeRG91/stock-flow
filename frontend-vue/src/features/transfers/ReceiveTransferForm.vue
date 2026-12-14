<script setup lang="ts">
import { computed, ref, shallowRef, useId } from "vue";
import type { ReceiveTransferRequest, TransferDetailsDto } from "@/types/api";
import { useReceiveTransfer } from "./useReceiveTransfer";
import { validateTransferReceipt } from "./validateTransferReceipt";

const props = defineProps<{
  transfer: TransferDetailsDto;
}>();

const formId = useId();
const quantities = ref<Record<string, string | number>>({});
const attempt = shallowRef<ReceiveTransferRequest | null>(null);
const submitting = ref(false);

const validationError = ref<{
  message: string;
  lineId?: string;
} | null>(null);

const openLines = computed(() =>
  props.transfer.lines.filter((line) => line.inTransitQuantity > 0),
);

const { mutate, isPending, isError, isSuccess, error, reset } =
  useReceiveTransfer(props.transfer.id);

function send(request: ReceiveTransferRequest) {
  if (submitting.value || isPending.value) return;

  submitting.value = true;

  mutate(request, {
    onSuccess: () => {
      attempt.value = null;
      quantities.value = {};
    },
    onSettled: () => {
      submitting.value = false;
    },
  });
}

function retry() {
  if (attempt.value) send(attempt.value);
}

function submit() {
  if (submitting.value || isPending.value || attempt.value) return;

  validationError.value = null;
  reset();

  const enteredQuantities = Object.fromEntries(
    Object.entries(quantities.value).map(([id, value]) => [id, String(value)]),
  );

  const result = validateTransferReceipt(
    props.transfer.lines,
    enteredQuantities,
  );

  if (!result.valid) {
    validationError.value = result;

    if (result.lineId) {
      document.getElementById(`${formId}-${result.lineId}`)?.focus();
    }
    return;
  }

  const request: ReceiveTransferRequest = {
    receiptId: crypto.randomUUID(),
    expectedVersion: props.transfer.version,
    lines: result.lines,
  };

  attempt.value = request;
  send(request);
}
</script>

<template>
  <form
    v-if="openLines.length > 0 || attempt"
    :aria-labelledby="`${formId}-heading`"
    novalidate
    class="space-y-4 rounded-xl border border-border bg-card p-6 shadow-sm"
    @submit.prevent="submit"
  >
    <h2 :id="`${formId}-heading`" class="font-semibold">
      Receive transferred stock
    </h2>

    <p class="text-sm text-muted-foreground">
      Enter quantities physically received at
      {{ transfer.destinationWarehouseName }}. Leave other products blank.
    </p>

    <fieldset :disabled="attempt !== null" class="space-y-4">
      <div v-for="line in openLines" :key="line.id" class="space-y-2">
        <label :for="`${formId}-${line.id}`" class="block text-sm font-medium">
          {{ line.productName }} ({{ line.productSku }})
        </label>

        <input
          :id="`${formId}-${line.id}`"
          v-model="quantities[line.id]"
          type="number"
          min="1"
          :max="line.inTransitQuantity"
          step="1"
          :aria-invalid="validationError?.lineId === line.id"
          :aria-describedby="
            validationError?.lineId === line.id
              ? `${formId}-${line.id}-remaining ${formId}-${line.id}-error`
              : `${formId}-${line.id}-remaining`
          "
          class="min-h-11 w-full rounded-lg border border-border bg-card px-3 text-sm focus-visible:outline-2 focus-visible:outline-primary aria-invalid:border-red-700"
          @input="validationError = null"
        />

        <p
          :id="`${formId}-${line.id}-remaining`"
          class="text-sm text-muted-foreground"
        >
          Dispatched: {{ line.dispatchedQuantity }} · Received:
          {{ line.receivedQuantity }} · In transit: {{ line.inTransitQuantity }}
        </p>

        <p
          v-if="validationError?.lineId === line.id"
          :id="`${formId}-${line.id}-error`"
          role="alert"
          class="text-sm text-red-700"
        >
          {{ validationError.message }}
        </p>
      </div>
    </fieldset>

    <p
      v-if="validationError && !validationError.lineId"
      role="alert"
      class="text-sm text-red-700"
    >
      {{ validationError.message }}
    </p>

    <div v-if="isError" role="alert" class="space-y-2 text-sm text-red-700">
      <p>{{ error?.message }}</p>
      <p>
        Retry the same confirmation to check whether it was recorded. If a
        conflict persists, review receipt history before starting another
        confirmation.
      </p>
    </div>

    <p v-if="isPending" role="status" class="text-sm text-muted-foreground">
      Confirming delivery…
    </p>

    <p v-if="isSuccess" role="status" class="text-sm text-green-800">
      Delivery confirmed.
    </p>

    <button
      v-if="attempt && isError"
      type="button"
      :disabled="isPending"
      class="min-h-11 rounded-lg bg-primary px-4 font-semibold text-primary-foreground disabled:opacity-60"
      @click="retry"
    >
      Retry confirmation
    </button>

    <button
      v-else
      type="submit"
      :disabled="attempt !== null || openLines.length === 0"
      class="min-h-11 rounded-lg bg-primary px-4 font-semibold text-primary-foreground disabled:opacity-60"
    >
      {{ isPending ? "Confirming…" : "Confirm receipt" }}
    </button>
  </form>

  <p v-else-if="isSuccess" role="status" class="text-sm text-green-800">
    Transfer receipt confirmed.
  </p>
</template>
