<script setup lang="ts">
import { computed } from "vue";
import type { StockReservationDto } from "@/types/api";

const props = defineProps<{
  reservation: StockReservationDto;
}>();

const events = computed(() => [
  {
    label: "Created",
    at: props.reservation.createdAt,
    actorId: props.reservation.createdByUserId,
  },
  {
    label: "Released",
    at: props.reservation.releasedAt,
    actorId: props.reservation.releasedByUserId,
  },
  {
    label: "Fulfilled",
    at: props.reservation.fulfilledAt,
    actorId: props.reservation.fulfilledByUserId,
  },
]);

const dateFormatter = new Intl.DateTimeFormat(undefined, {
  dateStyle: "medium",
  timeStyle: "short",
  timeZone: "Europe/Luxembourg",
});

function formatDate(value: string) {
  return dateFormatter.format(new Date(value));
}
</script>

<template>
  <section
    aria-label="Reservation history"
    class="space-y-4 border-t border-border pt-6"
  >
    <h3 class="font-semibold">History</h3>

    <ol class="space-y-4">
      <template v-for="event in events" :key="event.label">
        <li v-if="event.at" class="space-y-1 text-sm">
          <p class="font-medium">{{ event.label }}</p>

          <time :datetime="event.at" class="text-muted-foreground">
            {{ formatDate(event.at) }}
          </time>

          <p
            v-if="event.actorId"
            class="text-xs text-muted-foreground wrap-break-word"
          >
            Actor ID: {{ event.actorId }}
          </p>
        </li>
      </template>
    </ol>
  </section>
</template>
