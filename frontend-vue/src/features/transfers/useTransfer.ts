import { computed, type Ref } from 'vue'
import { useQuery } from '@tanstack/vue-query'
import { getTransferById } from './api'

export function useTransfer(transferId: Ref<string>) {
  return useQuery({
    queryKey: ['transfers', 'detail', transferId],
    queryFn: ({ signal }) =>
      getTransferById(transferId.value, signal),
    enabled: computed(() => transferId.value.length > 0),
    staleTime: 0,
  })
}