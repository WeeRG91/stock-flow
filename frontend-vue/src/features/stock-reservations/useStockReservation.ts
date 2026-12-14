import { computed, type Ref } from "vue";
import { useQuery } from "@tanstack/vue-query";
import { getStockReservationById } from "./api";

export function useStockReservation(reservationId: Ref<string>) {
  return useQuery({
    queryKey: ["stock-reservations", "detail", reservationId],
    queryFn: ({ signal }) =>
      getStockReservationById(reservationId.value, signal),
    enabled: computed(() => reservationId.value.length > 0),
    staleTime: 0,
  });
}
