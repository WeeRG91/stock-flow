import { computed, ref, type Ref } from 'vue'
import { useQuery } from '@tanstack/vue-query'
import { getPurchasingNotifications } from './api'

export function usePurchasingNotifications(
  userId: Ref<string>,
  pageNumber: Ref<number> = ref(1),
  pageSize = 20,
) {
  const pagination = computed(() => ({
    pageNumber: pageNumber.value,
    pageSize,
  }))

  return useQuery({
    queryKey: ['purchasing-notifications', userId, pagination],
    queryFn: ({ signal }) =>
      getPurchasingNotifications(pageNumber.value, pageSize, signal),
    enabled: computed(() => userId.value.length > 0),
    staleTime: 0,
  })
}