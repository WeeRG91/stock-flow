import { computed, type Ref } from 'vue'
import { useQuery } from '@tanstack/vue-query'
import { getTransfers, type GetTransfersParameters } from './api'

export function useTransfers(parameters: Ref<GetTransfersParameters>) {
  const normalizedParameters = computed(() => ({
    pageNumber: parameters.value.pageNumber,
    pageSize: parameters.value.pageSize,
    status: parameters.value.status,
    search: parameters.value.search?.trim() || undefined,
  }))

  return useQuery({
    queryKey: ['transfers', 'list', normalizedParameters],
    queryFn: ({ signal }) =>
      getTransfers(normalizedParameters.value, signal),
    staleTime: 0,
  })
}