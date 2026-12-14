import { computed, type Ref } from "vue";
import { useQuery } from "@tanstack/vue-query";
import { getInventory } from "@/features/inventory/api";

export function useReservationAvailability(
  productId: Ref<string>,
  warehouseId: Ref<string>,
) {
  const parameters = computed(() => ({
    pageNumber: 1,
    pageSize: 1,
    productId: productId.value,
    warehouseId: warehouseId.value,
  }));

  return useQuery({
    queryKey: ["inventory", parameters],
    queryFn: ({ signal }) =>
      getInventory(
        1,
        1,
        {
          productId: productId.value,
          warehouseId: warehouseId.value,
        },
        signal,
      ),
    enabled: computed(
      () => productId.value.length > 0 && warehouseId.value.length > 0,
    ),
    staleTime: 0,
  });
}
