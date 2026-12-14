import { computed, type Ref } from 'vue'
import { useQuery } from '@tanstack/vue-query'
import { getPurchaseOrderById } from './api'

export function usePurchaseOrder(orderId: Ref<string>) {
  return useQuery({
    queryKey: ['purchase-orders', 'detail', orderId],
    queryFn: ({ signal }) => getPurchaseOrderById(orderId.value, signal),
    enabled: computed(() => orderId.value.length > 0),
    staleTime: 0,
  })
}