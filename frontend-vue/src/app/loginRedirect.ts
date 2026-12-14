import type { Router } from 'vue-router'

export function getLoginRedirect(router: Router, redirect: unknown): string {
  if (
    typeof redirect !== 'string' ||
    !redirect.startsWith('/') ||
    redirect.startsWith('//') ||
    /[\\\u0000-\u0020]/.test(redirect)
  ) {
    return '/'
  }

  try {
    const destination = router.resolve(redirect)

    return destination.meta.requiresAuth === true
      ? destination.fullPath
      : '/'
  } catch {
    return '/'
  }
}
