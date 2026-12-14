<script setup lang="ts">
defineProps<{
  isActive: boolean
}>()
</script>

<template>
  <span
    class="rounded-full px-2.5 py-1 text-xs font-medium"
    :class="isActive
      ? 'bg-green-100 text-green-800'
      : 'bg-muted text-muted-foreground'"
  >
    {{ isActive ? 'Active' : 'Inactive' }}
  </span>
</template>