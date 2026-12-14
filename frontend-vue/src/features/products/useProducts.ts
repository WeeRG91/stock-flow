import { useQuery } from '@tanstack/vue-query'
import { getProducts } from './api'

export function useProducts() {
  return useQuery({
    queryKey: ['products'],
    queryFn: ({ signal }) => getProducts(signal),
    staleTime: 60_000,
  })
}