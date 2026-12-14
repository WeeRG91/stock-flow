import { computed, type Ref } from 'vue'
import { useQuery } from '@tanstack/vue-query'
import { getSupplierById } from './api'

export function useSupplier(supplierId: Ref<string>) {
  return useQuery({
    queryKey: ['suppliers', 'detail', supplierId],
    queryFn: ({ signal }) => getSupplierById(supplierId.value, signal),
    enabled: computed(() => supplierId.value.length > 0),
    staleTime: 0,
  })
}