import { computed, type Ref } from 'vue'
import { useQuery } from '@tanstack/vue-query'
import { getSuppliers, type GetSuppliersParameters } from './api'

export function useSuppliers(parameters: Ref<GetSuppliersParameters>) {
  const normalizedParameters = computed(() => ({
    pageNumber: parameters.value.pageNumber,
    pageSize: parameters.value.pageSize,
    search: parameters.value.search?.trim() || undefined,
    isActive: parameters.value.isActive,
  }))

  return useQuery({
    queryKey: ['suppliers', 'list', normalizedParameters],
    queryFn: ({ signal }) =>
      getSuppliers(normalizedParameters.value, signal),
    staleTime: 0,
  })
}