import { useMutation, useQueryClient } from '@tanstack/vue-query'
import { markPurchasingNotificationAsRead } from './api'

export function useMarkPurchasingNotificationAsRead() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: markPurchasingNotificationAsRead,
    retry: false,
    onSuccess: async () => {
      await queryClient.invalidateQueries({
        queryKey: ['purchasing-notifications'],
      })
    },
  })
}