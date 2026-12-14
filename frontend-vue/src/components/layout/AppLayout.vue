<script setup lang="ts">
import { useLogout } from "@/features/auth/useLogout.ts";
import AppNavigation from "./AppNavigation.vue";
import AppBrand from "@/components/AppBrand.vue";
import type { CurrentUserResponse } from "@/types/api";
import { computed, ref, useId, watch } from "vue";
import { RouterLink, useRoute } from "vue-router";
import { Menu, X } from "lucide-vue-next";
import { usePurchasingRealtime } from "@/features/purchasing-notification/usePurchasingRealtime.ts";
import { useTransferRealtime } from "@/features/transfers/useTransferRealtime.ts";

const props = defineProps<{
  user: CurrentUserResponse;
}>();

const purchasingUserId = computed(() =>
  props.user.capabilities.includes("PurchaseOrders.Read") ? props.user.id : "",
);

usePurchasingRealtime(purchasingUserId);

const transferUserId = computed(() =>
  props.user.capabilities.includes("Transfers.Read") ? props.user.id : "",
);

useTransferRealtime(transferUserId);

const {
  mutate: signOut,
  isPending: isSigningOut,
  isError: logoutFailed,
  error: logoutError,
} = useLogout();

const navigationOpen = ref<boolean>(false);
const navigationId = useId();
const route = useRoute();

function handleSignOut() {
  if (isSigningOut.value) return;
  signOut();
}

watch(
  () => route.fullPath,
  () => {
    navigationOpen.value = false;
  },
);
</script>

<template>
  <div
    class="min-h-screen bg-background lg:grid lg:grid-cols-[16rem_minmax(0,1fr)]"
  >
    <a
      href="#main-content"
      class="sr-only z-50 rounded-lg bg-primary px-4 py-3 font-semibold text-primary-foreground shadow-sm focus:not-sr-only focus:fixed focus:left-4 focus:top-4 focus-visible:outline-2 focus-visible:outline-offset-4 focus-visible:outline-foreground"
    >
      Skip to main content
    </a>

    <aside
      class="border-b border-border bg-sidebar text-sidebar-foreground lg:sticky lg:top-0 lg:h-screen lg:border-b-0 lg:border-r"
    >
      <div class="flex items-center justify-between gap-4 px-6 py-5">
        <RouterLink
          :to="{ name: 'dashboard' }"
          class="min-w-0 rounded-lg focus-visible:outline-2 focus-visible:outline-offset-4 focus-visible:outline-primary"
          @click="navigationOpen = false"
        >
          <AppBrand />
        </RouterLink>

        <button
          type="button"
          class="flex size-11 shrink-0 items-center justify-center rounded-lg border border-sidebar-foreground/30 lg:hidden"
          :aria-label="navigationOpen ? 'Hide navigation' : 'Show navigation'"
          :aria-expanded="navigationOpen"
          :aria-controls="navigationId"
          @click="navigationOpen = !navigationOpen"
        >
          <X v-if="navigationOpen" class="size-5" aria-hidden="true" />
          <Menu v-else class="size-5" aria-hidden="true" />
        </button>
      </div>

      <div
        :id="navigationId"
        class="p-4 lg:block"
        :class="navigationOpen ? 'block' : 'hidden'"
      >
        <AppNavigation @navigate="navigationOpen = false" />
      </div>
    </aside>

    <div class="min-w-0">
      <header
        class="flex min-h-20 items-center gap-4 border-b border-border bg-card px-6 py-3"
      >
        <div>
          <p class="text-sm font-semibold">Operations workspace</p>
          <p class="mt-1 text-xs text-muted-foreground">
            Inventory and supplier management
          </p>
        </div>

        <div class="ml-auto min-w-0 text-right">
          <p
            class="max-w-48 truncate text-sm font-semibold"
            :title="user.displayName"
          >
            {{ user.displayName }}
          </p>

          <p
            class="max-w-48 truncate text-xs text-muted-foreground"
            :title="user.roles.join(', ')"
          >
            {{ user.roles.join(", ") }}
          </p>
        </div>

        <div class="shrink-0 border-l border-border pl-4">
          <button
            type="button"
            :disabled="isSigningOut"
            class="min-h-11 rounded-lg bg-primary px-4 py-2 text-sm font-semibold text-primary-foreground disabled:opacity-60"
            @click="handleSignOut"
          >
            {{ isSigningOut ? "Signing out…" : "Sign out" }}
          </button>
        </div>
      </header>

      <p
        v-if="logoutFailed"
        role="alert"
        class="px-6 py-3 text-sm text-red-700"
      >
        {{ logoutError?.message ?? "Couldn't sign out. Please try again." }}
      </p>

      <main
        id="main-content"
        tabindex="-1"
        class="mx-auto w-full max-w-7xl space-y-6 p-4 sm:p-6 lg:p-8"
      >
        <slot />
      </main>
    </div>
  </div>
</template>
