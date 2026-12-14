<script setup lang="ts">
import { useId } from 'vue'
import { RouterLink } from 'vue-router'
import { ArrowUpRight, Boxes, Package, Truck, Warehouse } from 'lucide-vue-next'
import PageHeader from '@/components/PageHeader.vue'

const headingId = useId()

const sections = [
  {
    to: '/inventory',
    title: 'Inventory',
    description: 'Review stock balances and record incoming stock.',
    icon: Boxes,
  },
  {
    to: '/products',
    title: 'Products',
    description: 'Browse product names, SKUs, and descriptions.',
    icon: Package,
  },
  {
    to: '/warehouses',
    title: 'Warehouses',
    description: 'Find warehouse locations and their current status.',
    icon: Warehouse,
  },
  {
    to: '/suppliers',
    title: 'Suppliers',
    description: 'View suppliers and manage their contact information.',
    icon: Truck,
  },
]
</script>

<template>
  <div class="space-y-8">
    <PageHeader
      title="Dashboard"
      description="Your workspace for NovaTrade's inventory and supplier operations."
    />

    <section :aria-labelledby="headingId" class="space-y-4">
      <div>
        <h2 :id="headingId" class="font-semibold">Explore your workspace</h2>
        <p class="mt-1 text-sm text-muted-foreground">
          Choose an area to get started.
        </p>
      </div>

      <div class="grid gap-4 sm:grid-cols-2">
        <RouterLink
          v-for="section in sections"
          :key="section.to"
          :to="section.to"
          class="group flex items-start gap-4 rounded-xl border border-border bg-card p-6 shadow-sm transition-colors hover:border-primary hover:bg-primary/5 focus-visible:outline-2 focus-visible:outline-offset-4 focus-visible:outline-foreground motion-reduce:transition-none"
        >
          <span
            class="flex size-12 shrink-0 items-center justify-center rounded-xl bg-primary text-primary-foreground"
          >
            <component
              :is="section.icon"
              aria-hidden="true"
              class="size-6"
              :stroke-width="1.75"
            />
          </span>

          <div class="min-w-0 flex-1">
            <h3 class="font-semibold">{{ section.title }}</h3>
            <p class="mt-2 text-sm leading-6 text-muted-foreground">
              {{ section.description }}
            </p>
          </div>

          <ArrowUpRight
            aria-hidden="true"
            class="size-5 shrink-0 text-muted-foreground group-hover:text-foreground"
          />
        </RouterLink>
      </div>
    </section>
  </div>
</template>
