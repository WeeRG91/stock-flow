import { useMutation, useQueryClient } from '@tanstack/vue-query'
import { ApiError } from '@/lib/ApiError'
import { receiveStock } from './api'

export function useReceiveStock() {
  const queryClient = useQueryClient()

  function refreshInventory() {
    return queryClient.invalidateQueries({
      queryKey: ['inventory'],
    })
  }

  return useMutation({
    mutationFn: receiveStock,
    retry: false,
    onSuccess: refreshInventory,
    onError: async (error) => {
      if (error instanceof ApiError && error.status === 409) {
        await refreshInventory()
      }
    },
  })
}