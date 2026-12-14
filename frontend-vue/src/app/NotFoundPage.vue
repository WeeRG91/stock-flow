<script setup lang="ts">
import { ArrowLeft, FileQuestion } from 'lucide-vue-next'
import { RouterLink, useRouter } from 'vue-router'

const router = useRouter()

function goBack() {
  const previous: unknown = window.history.state?.back

  if (typeof previous === 'string' && previous.startsWith('/')) {
    router.back()
  } else {
    void router.replace({ name: 'dashboard' })
  }
}
</script>

<template>
  <section
    aria-labelledby="not-found-heading"
    class="rounded-xl border border-border bg-card px-6 py-16 text-center shadow-sm"
  >
    <span
      class="mx-auto flex size-14 items-center justify-center rounded-xl bg-primary text-primary-foreground"
    >
      <FileQuestion aria-hidden="true" class="size-7" />
    </span>

    <p class="mt-6 text-sm font-semibold text-muted-foreground">404</p>
    <h1
      id="not-found-heading"
      class="mt-2 text-2xl font-semibold tracking-tight"
    >
      Page not found
    </h1>
    <p class="mx-auto mt-3 max-w-sm text-sm leading-6 text-muted-foreground">
      The page you requested doesn't exist. Return to the dashboard
      to continue exploring your workspace.
    </p>

    <div class="mt-6 flex flex-wrap justify-center gap-3">
      <RouterLink
        :to="{ name: 'dashboard' }"
        class="inline-flex min-h-11 items-center justify-center rounded-lg bg-primary px-4 py-2 text-sm font-semibold text-primary-foreground hover:bg-primary/90 focus-visible:outline-2 focus-visible:outline-offset-4 focus-visible:outline-foreground"
      >
        Return to dashboard
      </RouterLink>

      <button
        type="button"
        class="inline-flex min-h-11 items-center justify-center gap-2 rounded-lg border border-border px-4 py-2 text-sm font-medium hover:bg-muted focus-visible:outline-2 focus-visible:outline-offset-4 focus-visible:outline-foreground"
        @click="goBack"
      >
        <ArrowLeft aria-hidden="true" class="size-4" />
        Go back
      </button>
    </div>
  </section>
</template>
