import { useQuery } from '@tanstack/vue-query'
import { getGoodsReceiptHistory } from './api'

export function useGoodsReceiptHistory(orderId: string) {
  return useQuery({
    queryKey: ['purchase-orders', 'receipt-history', orderId],
    queryFn: ({ signal }) => getGoodsReceiptHistory(orderId, signal),
    enabled: orderId.length > 0,
    staleTime: 0,
  })
}