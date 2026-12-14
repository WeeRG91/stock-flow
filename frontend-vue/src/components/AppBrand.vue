<script setup lang="ts">
import { Boxes } from 'lucide-vue-next'
</script>

<template>
  <div class="flex min-w-0 items-center gap-3">
    <span
      class="flex size-11 shrink-0 items-center justify-center rounded-xl bg-primary text-primary-foreground shadow-sm"
    >
      <Boxes aria-hidden="true" class="size-6" :stroke-width="1.75" />
    </span>

    <div class="min-w-0">
      <p class="text-xl font-semibold tracking-tight">StockFlow</p>
      <p class="mt-0.5 text-xs opacity-70">NovaTrade operations</p>
    </div>
  </div>
</template>
