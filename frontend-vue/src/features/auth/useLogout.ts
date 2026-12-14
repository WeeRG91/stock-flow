import { useMutation, useQueryClient } from '@tanstack/vue-query'
import { ApiError } from '@/lib/ApiError'
import type { CurrentUserResponse } from '@/types/api'
import { logout } from './api'

export function useLogout() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: async () => {
      try {
        await logout()
      } catch (error) {
        // An expired session already has the desired signed-out state.
        if (error instanceof ApiError && error.status === 401) return
        throw error
      }
    },
    retry: false,
    gcTime: 0,
    onSuccess: async () => {
      await queryClient.cancelQueries()

      queryClient.removeQueries({
        predicate: (query) => query.queryKey[0] !== 'auth',
      })

      queryClient.setQueryData<CurrentUserResponse | null>(['auth', 'me'], null)
      queryClient.getMutationCache().clear()
    },
  })
}
