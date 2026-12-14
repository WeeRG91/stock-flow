import { computed, type Ref } from 'vue'
import { useQuery } from '@tanstack/vue-query'
import { getWarehouseById } from './api'

export function useWarehouse(warehouseId: Ref<string>) {
  return useQuery({
    queryKey: ['warehouses', 'detail', warehouseId],
    queryFn: ({ signal }) => getWarehouseById(warehouseId.value, signal),
    enabled: computed(() => warehouseId.value.length > 0),
    staleTime: 0,
  })
}