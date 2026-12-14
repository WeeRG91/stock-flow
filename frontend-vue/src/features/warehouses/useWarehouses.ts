import { useQuery } from '@tanstack/vue-query'
import { getWarehouses } from './api'

export function useWarehouses() {
  return useQuery({
    queryKey: ['warehouses'],
    queryFn: ({ signal }) => getWarehouses(signal),
    staleTime: 60_000,
  })
}