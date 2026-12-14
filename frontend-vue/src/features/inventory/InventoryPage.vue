<script setup lang="ts">
import PageHeader from "@/components/PageHeader.vue";
import FeedbackPanel from "@/components/FeedbackPanel.vue";
import { usePermissions } from "@/features/auth/usePermissions";
import FilteredInventoryBalances from "./FilteredInventoryBalances.vue";
import ReceiveStockSection from "./ReceiveStockSection.vue";
import { useInventoryRealtime } from "./useInventoryRealtime.ts";

const { can } = usePermissions();
const connectionStatus = useInventoryRealtime();
</script>

<template>
  <div class="space-y-6">
    <PageHeader
      title="Inventory"
      description="Review stock balances across NovaTrade's warehouses."
    >
      <template #actions>
        <span
          role="status"
          class="inline-flex min-h-9 items-center gap-2 rounded-full border border-border px-3 py-1.5 text-xs font-medium"
          :class="
            connectionStatus === 'connected'
              ? 'bg-primary text-primary-foreground'
              : 'bg-card text-muted-foreground'
          "
        >
          <span aria-hidden="true" class="size-2 rounded-full bg-current" />
          {{
            connectionStatus === "connected"
              ? "Live updates connected"
              : connectionStatus === "connecting"
                ? "Connecting to live updates…"
                : connectionStatus === "reconnecting"
                  ? "Reconnecting to live updates…"
                  : "Disconnected · retrying automatically…"
          }}
        </span>
      </template>
    </PageHeader>

    <ReceiveStockSection v-if="can('Inventory.Receive')" />

    <FilteredInventoryBalances v-if="can('Inventory.Read')" :filters="{}" />

    <FeedbackPanel v-else title="Inventory access unavailable" role="alert">
      <p>Your account doesn't have permission to view inventory balances.</p>
    </FeedbackPanel>
  </div>
</template>
