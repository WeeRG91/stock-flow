import { computed, type Ref } from 'vue'
import { useQuery } from '@tanstack/vue-query'
import { getProductById } from './api'

export function useProduct(productId: Ref<string>) {
  return useQuery({
    queryKey: ['products', 'detail', productId],
    queryFn: ({ signal }) => getProductById(productId.value, signal),
    enabled: computed(() => productId.value.length > 0),
    staleTime: 0,
  })
}