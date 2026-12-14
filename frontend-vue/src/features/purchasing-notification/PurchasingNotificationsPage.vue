<script setup lang="ts">
import { computed, ref, watch } from "vue";
import { RouterLink } from "vue-router";
import PageHeader from "@/components/PageHeader.vue";
import FeedbackPanel from "@/components/FeedbackPanel.vue";
import { usePermissions } from "@/features/auth/usePermissions";
import type { PurchasingNotificationKind } from "@/types/api";
import { usePurchasingNotifications } from "./usePurchasingNotifications";
import { useMarkPurchasingNotificationAsRead } from "./useMarkPurchasingNotificationAsRead";

const { can, user } = usePermissions();
const pageNumber = ref(1);

const userId = computed(() =>
  can("PurchaseOrders.Read") ? (user.value?.id ?? "") : "",
);

watch(
  userId,
  () => {
    pageNumber.value = 1;
  },
  { flush: "sync" },
);

const {
  data: inbox,
  isPending,
  isError,
  isFetching,
  error,
  refetch,
} = usePurchasingNotifications(userId, pageNumber);

const notificationLabels: Record<PurchasingNotificationKind, string> = {
  1: "Purchase order submitted for approval",
  2: "Purchase order approved",
  3: "Purchase order rejected",
};

const totalPages = computed(() =>
  Math.max(
    1,
    Math.ceil((inbox.value?.totalCount ?? 0) / (inbox.value?.pageSize ?? 20)),
  ),
);

const dateFormat = new Intl.DateTimeFormat(undefined, {
  dateStyle: "medium",
  timeStyle: "short",
  timeZone: "Europe/Luxembourg",
});

function formatDate(value: string) {
  return dateFormat.format(new Date(value));
}

const {
  mutate: markAsRead,
  isPending: markingAsRead,
  isError: markingFailed,
  error: markingError,
  variables: markingId,
} = useMarkPurchasingNotificationAsRead();

function markNotification(notificationId: string) {
  if (markingAsRead.value) return;
  markAsRead(notificationId);
}
</script>

<template>
  <div class="space-y-6">
    <PageHeader
      title="Purchasing notifications"
      description="Review purchase order submissions and decisions."
    />

    <FeedbackPanel
      v-if="!can('PurchaseOrders.Read')"
      title="Purchasing notifications unavailable"
      role="alert"
    >
      <p>
        Your account doesn't have permission to view purchasing notifications.
      </p>
    </FeedbackPanel>

    <template v-else>
      <FeedbackPanel
        v-if="isPending"
        title="Loading notifications"
        role="status"
      >
        <p>Fetching your purchasing inbox…</p>
      </FeedbackPanel>

      <p v-if="markingFailed" role="alert" class="text-sm text-red-700">
        {{ markingError?.message ?? "Couldn't mark the notification as read." }}
      </p>

      <FeedbackPanel
        v-else-if="isError"
        title="Couldn't load notifications"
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

      <template v-else-if="inbox">
        <p role="status" class="text-sm text-muted-foreground">
          {{ inbox.unreadCount }} unread
        </p>

        <FeedbackPanel
          v-if="inbox.items.length === 0"
          title="No notifications to display"
        >
          <p>
            {{
              inbox.totalCount === 0
                ? "You have no purchasing notifications."
                : "There are no notifications on this page."
            }}
          </p>
        </FeedbackPanel>

        <ul
          v-else
          aria-label="Purchasing notifications"
          class="divide-y divide-border rounded-xl border border-border bg-card"
        >
          <li
            v-for="item in inbox.items"
            :key="item.id"
            class="flex flex-wrap items-start gap-4 p-4"
          >
            <div class="min-w-0 flex-1 space-y-1">
              <p class="font-medium">
                {{ notificationLabels[item.kind] }}
              </p>

              <p class="text-sm text-muted-foreground">
                <time :datetime="item.createdAt">
                  {{ formatDate(item.createdAt) }}
                </time>
                {{ item.readAt === null ? " · Unread" : "" }}
              </p>

              <RouterLink
                :to="{
                  name: 'purchase-order-details',
                  params: { id: item.purchaseOrderId },
                }"
                @click="item.readAt === null && markNotification(item.id)"
                class="inline-flex min-h-11 items-center rounded-sm text-sm underline underline-offset-4 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary"
              >
                Open purchase order
              </RouterLink>
            </div>

            <button
              v-if="item.readAt === null"
              type="button"
              :disabled="markingAsRead"
              class="min-h-11 rounded-lg border border-border px-4 text-sm disabled:opacity-60"
              @click="markNotification(item.id)"
            >
              {{
                markingAsRead && markingId === item.id
                  ? "Marking as read…"
                  : "Mark as read"
              }}
            </button>
          </li>
        </ul>
      </template>

      <nav
        v-if="inbox || pageNumber > 1"
        aria-label="Notification pages"
        class="flex flex-wrap items-center gap-3"
      >
        <button
          type="button"
          :disabled="pageNumber <= 1 || isFetching"
          class="min-h-11 rounded-lg border border-border bg-card px-4 disabled:opacity-60"
          @click="pageNumber--"
        >
          Previous
        </button>

        <span role="status" class="text-sm">
          Page {{ pageNumber }}
          <template v-if="inbox">of {{ totalPages }}</template>
        </span>

        <button
          type="button"
          :disabled="!inbox || pageNumber >= totalPages || isFetching"
          class="min-h-11 rounded-lg border border-border bg-card px-4 disabled:opacity-60"
          @click="pageNumber++"
        >
          Next
        </button>
      </nav>
    </template>
  </div>
</template>
