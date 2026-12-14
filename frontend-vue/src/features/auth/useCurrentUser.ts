import { useQuery, useQueryClient } from '@tanstack/vue-query'
import { getCurrentUser } from './api'

export function useCurrentUser() {
  const queryClient = useQueryClient()

  return useQuery({
    queryKey: ['auth', 'me'],
    queryFn: async ({ signal }) => {
      const user = await getCurrentUser(signal)

      // An older session check must not clear data after it was cancelled.
      signal.throwIfAborted()

      if (user === null) {
        const workspaceQueries = {
          predicate: (query: { queryKey: readonly unknown[] }) =>
            query.queryKey[0] !== 'auth',
        }

        await queryClient.cancelQueries(workspaceQueries)
        signal.throwIfAborted()

        queryClient.removeQueries(workspaceQueries)
        queryClient.getMutationCache().clear()
      }

      return user
    },
    staleTime: 0,
    retry: false,
    refetchOnWindowFocus: true,
    refetchInterval: 60_000,
    refetchIntervalInBackground: false,
  })
}
