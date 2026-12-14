<script setup lang="ts">
import { watchEffect } from 'vue'
import { RouterView, useRoute, useRouter } from 'vue-router'
import AppLayout from '@/components/layout/AppLayout.vue'
import { useCurrentUser } from '@/features/auth/useCurrentUser'

const router = useRouter()
const route = useRoute()
const {
  data: user,
  isPending,
  isError,
  isSuccess,
  isFetching,
  error,
  refetch,
} = useCurrentUser()

watchEffect(() => {
  if (isSuccess.value && !isFetching.value && user.value === null) {
    void router.replace({
      name: 'login',
      query: { redirect: route.fullPath },
    })
  }
})
</script>

<template>
  <main
    v-if="isPending"
    class="flex min-h-screen items-center justify-center p-6"
  >
    <p role="status">Checking your session…</p>
  </main>

  <main
    v-else-if="isError"
    class="flex min-h-screen flex-col items-center justify-center gap-4 p-6"
  >
    <p role="alert">
      {{ error?.message ?? "Couldn't check your session." }}
    </p>
    <button
      type="button"
      :disabled="isFetching"
      class="min-h-11 rounded-lg bg-primary px-4 py-2 text-primary-foreground disabled:opacity-60"
      @click="refetch()"
    >
      {{ isFetching ? 'Checking session…' : 'Try again' }}
    </button>
  </main>

  <AppLayout v-else-if="user" :user="user">
    <RouterView />
  </AppLayout>

  <main v-else class="flex min-h-screen items-center justify-center p-6">
    <p role="status">Opening sign in…</p>
  </main>
</template>
