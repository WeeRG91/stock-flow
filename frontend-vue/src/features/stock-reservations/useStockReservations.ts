import { computed, type Ref } from "vue";
import { useQuery } from "@tanstack/vue-query";
import {
  getStockReservations,
  type GetStockReservationParameters,
} from "./api";

export function useStockReservations(
  parameters: Ref<GetStockReservationParameters>,
) {
  const normalizedParameters = computed(() => ({
    pageNumber: parameters.value.pageNumber,
    pageSize: parameters.value.pageSize,
    status: parameters.value.status,
    search: parameters.value.search?.trim() || undefined,
    inventoryId: parameters.value.inventoryId || undefined,
  }));

  return useQuery({
    queryKey: ["stock-reservations", "list", normalizedParameters],
    queryFn: ({ signal }) =>
      getStockReservations(normalizedParameters.value, signal),
    staleTime: 0,
  });
}
