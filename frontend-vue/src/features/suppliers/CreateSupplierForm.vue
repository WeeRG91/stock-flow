<script setup lang="ts">
import { reactive, ref } from 'vue'
import { ApiError } from '@/lib/ApiError'
import {
  createSupplierSchema,
  type CreateSupplierFormValues,
} from './createSupplierSchema'
import { useCreateSupplier } from './useCreateSupplier'

type FieldName = keyof CreateSupplierFormValues

const fields = [
  { name: 'code', serverName: 'Code', label: 'Code', type: 'text' },
  { name: 'name', serverName: 'Name', label: 'Name', type: 'text' },
  {
    name: 'contactEmail',
    serverName: 'ContactEmail',
    label: 'Contact email',
    type: 'email',
  },
  {
    name: 'phoneNumber',
    serverName: 'PhoneNumber',
    label: 'Phone number (optional)',
    type: 'tel',
  },
] as const

function emptyForm(): CreateSupplierFormValues {
  return {
    code: '',
    name: '',
    contactEmail: '',
    phoneNumber: '',
  }
}

const form = reactive(emptyForm())
const errors = ref<Partial<Record<FieldName, string>>>({})
const codeInput = ref<HTMLInputElement | null>(null)

const {
  mutate,
  data,
  isPending,
  isSuccess,
  isError,
  error,
  reset: resetMutation,
} = useCreateSupplier()

function submit() {
  if (isPending.value) return

  errors.value = {}
  resetMutation()

  const result = createSupplierSchema.safeParse(form)

  if (!result.success) {
    for (const issue of result.error.issues) {
      const field = fields.find(
        (field) => field.name === issue.path[0],
      )

      if (field) errors.value[field.name] = issue.message
    }
    return
  }

  mutate(
    {
      ...result.data,
      phoneNumber: result.data.phoneNumber || null,
    },
    {
      onSuccess: () => {
        Object.assign(form, emptyForm())
      },
      onError: (error) => {
        if (!(error instanceof ApiError)) return

        if (error.status === 409) {
          errors.value.code = 'This supplier code is already in use.'
          codeInput.value?.focus()
          return
        }

        if (error.status !== 400) return

        const serverErrors = error.problem?.errors
        if (!serverErrors) return

        for (const field of fields) {
          const messages =
            serverErrors[field.name] ?? serverErrors[field.serverName]

          if (messages?.length) {
            errors.value[field.name] = messages.join(' ')
          }
        }
      },
    },
  )
}
</script>

<template>
  <form
    aria-labelledby="create-supplier-heading"
    novalidate
    class="space-y-6 rounded-xl border border-border bg-card p-6 shadow-sm"
    @submit.prevent="submit"
  >
    <div class="space-y-1">
      <h2 id="create-supplier-heading" class="font-semibold">
        Create supplier
      </h2>
      <p class="text-sm text-muted-foreground">
        Add a supplier and their primary contact information.
      </p>
    </div>

    <fieldset
      :disabled="isPending"
      class="grid min-w-0 items-start gap-5 sm:grid-cols-2"
    >
      <div
        v-for="field in fields"
        :key="field.name"
        class="min-w-0 space-y-2"
      >
        <label
          :for="`create-supplier-${field.name}`"
          class="block text-sm font-medium"
        >
          {{ field.label }}
        </label>

        <input
          :id="`create-supplier-${field.name}`"
          :ref="(element) => {
            if (field.name === 'code') {
              codeInput = element as HTMLInputElement | null
            }
          }"
          v-model="form[field.name]"
          :type="field.type"
          :aria-invalid="Boolean(errors[field.name])"
          :aria-describedby="errors[field.name]
            ? `create-supplier-${field.name}-error`
            : undefined"
          class="min-h-11 w-full rounded-lg border border-border bg-card px-3 text-sm focus-visible:outline-2 focus-visible:outline-primary aria-invalid:border-red-700"
        />

        <p
          v-if="errors[field.name]"
          :id="`create-supplier-${field.name}-error`"
          class="text-sm text-red-700"
        >
          {{ errors[field.name] }}
        </p>
      </div>
    </fieldset>

    <button
      type="submit"
      :disabled="isPending"
      class="min-h-11 rounded-lg bg-primary px-4 font-semibold text-primary-foreground disabled:opacity-60"
    >
      {{ isPending ? 'Creating supplier…' : 'Create supplier' }}
    </button>

    <p v-if="isSuccess && data" role="status" class="text-sm text-green-800">
      Supplier {{ data.code }} created successfully.
    </p>

    <p v-if="isError" role="alert" class="text-sm text-red-700">
      {{ error instanceof ApiError
        ? error.message
        : "Couldn't confirm creation. Check the supplier list before submitting again." }}
    </p>
  </form>
</template>