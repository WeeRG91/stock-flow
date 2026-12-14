<script setup lang="ts">
import { nextTick, ref, watch, watchEffect } from "vue";
import { useRoute, useRouter } from "vue-router";
import PageHeader from "../../components/PageHeader.vue";
import AppBrand from "@/components/AppBrand.vue";
import { useLogin } from "./useLogin";
import { useCurrentUser } from "./useCurrentUser";
import { getLoginRedirect } from "@/app/loginRedirect";
import { ApiError } from "@/lib/ApiError";
import { loginSchema, type LoginFormValues } from "./loginSchema";

const router = useRouter();
const route = useRoute();
const { data: user, isFetching: checkingSession } = useCurrentUser();

watchEffect(() => {
  if (user.value && !checkingSession.value) {
    void router.replace(getLoginRedirect(router, route.query.redirect));
  }
});

const email = ref("");
const password = ref("");
const emailInput = ref<HTMLInputElement | null>(null);
const passwordInput = ref<HTMLInputElement | null>(null);
type FieldName = keyof LoginFormValues;
const errors = ref<Partial<Record<FieldName, string>>>({});
const touched = ref<Partial<Record<FieldName, boolean>>>({});

const { mutate, isPending, isError, error, reset } = useLogin();

function validateField(field: FieldName) {
  touched.value[field] = true;
  const value = field === 'email' ? email.value : password.value;
  const result = loginSchema.shape[field].safeParse(value);

  if (result.success) delete errors.value[field];
  else errors.value[field] = result.error.issues[0]?.message;
}

watch(email, () => {
  if (touched.value.email) validateField('email');
});
watch(password, () => {
  if (touched.value.password) validateField('password');
});

async function focusFirstError() {
  await nextTick();
  if (errors.value.email) emailInput.value?.focus();
  else if (errors.value.password) passwordInput.value?.focus();
}

function submit() {
  if (isPending.value) return;

  reset();
  errors.value = {};
  touched.value = { email: true, password: true };
  const result = loginSchema.safeParse({
    email: email.value,
    password: password.value,
  });

  if (!result.success) {
    for (const issue of result.error.issues) {
      const field = issue.path[0];
      if ((field === 'email' || field === 'password') && !errors.value[field]) {
        errors.value[field] = issue.message;
      }
    }
    focusFirstError();
    return;
  }

  mutate(
    result.data,
    {
      onSettled: () => {
        touched.value.password = false;
        password.value = "";
      },
      onError: (error) => {
        if (!(error instanceof ApiError) || error.status !== 400) return;
        const serverErrors = error.problem?.errors;
        if (!serverErrors) return;

        for (const [field, serverField] of [
          ['email', 'Email'],
          ['password', 'Password'],
        ] as const) {
          const messages = serverErrors[field] ?? serverErrors[serverField];
          if (messages?.length) errors.value[field] = messages.join(' ');
        }
        focusFirstError();
      },
    },
  );
}
</script>

<template>
  <main class="flex min-h-screen items-center justify-center px-4 py-10">
    <div class="w-full max-w-md space-y-8">
      <AppBrand />

      <PageHeader
        title="Sign in to StockFlow"
        description="Use your NovaTrade account to continue."
      />

      <form
        novalidate
        class="space-y-6 rounded-xl border border-border bg-card p-6 shadow-sm"
        @submit.prevent="submit"
      >
        <fieldset :disabled="isPending" class="min-w-0 space-y-5">
          <div class="space-y-2">
            <label for="login-email" class="block text-sm font-medium">
              Email
            </label>
            <input
              id="login-email"
              ref="emailInput"
              v-model="email"
              type="email"
              autocomplete="username"
              required
              :aria-invalid="Boolean(errors.email)"
              :aria-describedby="errors.email ? 'login-email-error' : undefined"
              class="min-h-11 w-full rounded-lg border border-border px-3 focus-visible:outline-2 focus-visible:outline-primary aria-invalid:border-red-700"
              @blur="validateField('email')"
            />
            <p v-if="errors.email" id="login-email-error" role="alert" class="text-sm text-red-700">
              {{ errors.email }}
            </p>
          </div>

          <div class="space-y-2">
            <label for="login-password" class="block text-sm font-medium">
              Password
            </label>
            <input
              id="login-password"
              ref="passwordInput"
              v-model="password"
              type="password"
              autocomplete="current-password"
              required
              :aria-invalid="Boolean(errors.password)"
              :aria-describedby="errors.password ? 'login-password-error' : undefined"
              class="min-h-11 w-full rounded-lg border border-border px-3 focus-visible:outline-2 focus-visible:outline-primary aria-invalid:border-red-700"
              @blur="validateField('password')"
            />
            <p v-if="errors.password" id="login-password-error" role="alert" class="text-sm text-red-700">
              {{ errors.password }}
            </p>
          </div>
        </fieldset>

        <button
          type="submit"
          :disabled="isPending"
          class="min-h-11 w-full rounded-lg bg-primary px-4 py-2 font-semibold text-primary-foreground disabled:opacity-60"
        >
          {{ isPending ? "Signing in…" : "Sign in" }}
        </button>

        <p v-if="isPending" role="status" class="text-sm text-muted-foreground">
          Checking your credentials…
        </p>

        <p v-if="isError" role="alert" class="text-sm text-red-700">
          {{ error?.message ?? "Couldn't sign in. Please try again." }}
        </p>
      </form>
    </div>
  </main>
</template>
