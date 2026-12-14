import { computed, type Ref } from 'vue'
import { useQuery } from '@tanstack/vue-query'
import {
  getPurchaseOrders,
  type GetPurchaseOrdersParameters,
} from './api'

export function usePurchaseOrders(
  parameters: Ref<GetPurchaseOrdersParameters>,
) {
  const normalizedParameters = computed(() => ({
    pageNumber: parameters.value.pageNumber,
    pageSize: parameters.value.pageSize,
    status: parameters.value.status,
    search: parameters.value.search?.trim() || undefined,
  }))

  return useQuery({
    queryKey: ['purchase-orders', 'list', normalizedParameters],
    queryFn: ({ signal }) =>
      getPurchaseOrders(normalizedParameters.value, signal),
    staleTime: 0,
  })
}