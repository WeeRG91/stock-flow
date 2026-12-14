import { computed, type Ref } from "vue";
import { useQuery } from "@tanstack/vue-query";
import { getInventory, type InventoryFilters } from "./api";

export function useInventory(
  pageNumber: Ref<number>,
  pageSize: number,
  filters: Ref<InventoryFilters>,
) {
  const parameters = computed(() => ({
    pageNumber: pageNumber.value,
    pageSize,
    ...filters.value,
  }));

  return useQuery({
    queryKey: ["inventory", parameters],
    queryFn: ({ signal }) =>
      getInventory(pageNumber.value, pageSize, filters.value, signal),
    staleTime: 0,
  });
}
