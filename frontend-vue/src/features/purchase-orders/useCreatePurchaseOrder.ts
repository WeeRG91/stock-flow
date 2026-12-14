import { useMutation, useQueryClient } from '@tanstack/vue-query'
import { createPurchaseOrder } from './api'

export function useCreatePurchaseOrder() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: createPurchaseOrder,
    retry: false,
    onSuccess: async () => {
      await queryClient.invalidateQueries({
        queryKey: ['purchase-orders', 'list'],
      })
    },
  })
}