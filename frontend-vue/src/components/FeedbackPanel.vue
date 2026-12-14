<script setup lang="ts">
defineProps<{
  title: string;
  role?: "status" | "alert";
}>();
</script>

<template>
  <div
    :role="role"
    class="space-y-3 rounded-xl border border-border bg-card p-6 shadow-sm"
  >
    <p class="font-semibold text-foreground">{{ title }}</p>

    <div class="space-y-3 text-sm leading-6 text-muted-foreground">
      <slot />
    </div>
  </div>
</template>
