<script setup lang="ts">
import { computed, ref } from "vue";
import type { StockReservationDto } from "@/types/api";
import { ApiError } from "@/lib/ApiError";
import { useReleaseStockReservation } from "./useReleaseStockReservation";
import { useFulfillStockReservation } from "./useFulfillStockReservation";

const props = defineProps<{
  reservation: StockReservationDto;
  refreshing: boolean;
  canRelease: boolean;
  canFulfill: boolean;
}>();

const emit = defineEmits<{
  refresh: [];
}>();

const submitting = ref(false);

const {
  mutateAsync: release,
  isPending: releasing,
  isSuccess: released,
  error: releaseError,
  reset: resetRelease,
} = useReleaseStockReservation();

const {
  mutateAsync: fulfill,
  isPending: fulfilling,
  isSuccess: fulfilled,
  error: fulfillError,
  reset: resetFulfill,
} = useFulfillStockReservation();

const pending = computed(() => releasing.value || fulfilling.value);
const actionError = computed(() => releaseError.value ?? fulfillError.value);

const visible = computed(
  () =>
    props.reservation.status === 1 ||
    pending.value ||
    Boolean(actionError.value) ||
    released.value ||
    fulfilled.value,
);

async function execute(action: "release" | "fulfill") {
  if (
    submitting.value ||
    pending.value ||
    props.refreshing ||
    props.reservation.status !== 1 ||
    (action === "release" && !props.canRelease) ||
    (action === "fulfill" && !props.canFulfill)
  )
    return;

  const message =
    action === "release"
      ? `Release ${props.reservation.quantity} reserved units? Physical stock will remain unchanged.`
      : `Fulfill this reservation? ${props.reservation.quantity} units will be physically removed from stock.`;

  if (!window.confirm(message)) return;

  submitting.value = true;
  resetRelease();
  resetFulfill();

  try {
    const variables = {
      reservationId: props.reservation.reservationId,
      expectedVersion: props.reservation.version,
    };

    if (action === "release") {
      await release(variables);
    } else {
      await fulfill(variables);
    }
  } catch {
    // The mutation exposes the error for display below.
  } finally {
    submitting.value = false;
  }
}
</script>

<template>
  <div v-if="visible" class="space-y-3">
    <div
      v-if="reservation.status === 1"
      class="flex flex-wrap gap-3 border-t border-border pt-6"
    >
      <button
        v-if="canRelease"
        type="button"
        :disabled="submitting || pending || refreshing"
        class="min-h-11 rounded-lg border border-border px-4 disabled:opacity-60"
        @click="execute('release')"
      >
        {{ releasing ? "Releasing…" : "Release reservation" }}
      </button>

      <button
        v-if="canFulfill"
        type="button"
        :disabled="submitting || pending || refreshing"
        class="min-h-11 rounded-lg bg-primary px-4 font-semibold text-primary-foreground disabled:opacity-60"
        @click="execute('fulfill')"
      >
        {{ fulfilling ? "Fulfilling…" : "Fulfill reservation" }}
      </button>
    </div>

    <p v-if="released" role="status" class="text-sm text-green-800">
      Reservation released successfully.
    </p>

    <p v-if="fulfilled" role="status" class="text-sm text-green-800">
      Reservation fulfilled successfully.
    </p>

    <div v-if="actionError" role="alert" class="space-y-2 text-sm">
      <p class="text-red-700">
        {{
          actionError instanceof ApiError
            ? actionError.message
            : "Couldn't confirm the operation."
        }}
      </p>

      <p class="text-muted-foreground">
        Refresh the reservation to review its current status before attempting
        another action.
      </p>

      <button
        type="button"
        :disabled="refreshing || pending || submitting"
        class="min-h-11 rounded-lg border border-border px-4 disabled:opacity-60"
        @click="emit('refresh')"
      >
        Refresh reservation
      </button>
    </div>
  </div>
</template>
