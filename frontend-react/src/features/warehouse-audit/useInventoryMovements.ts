import { useQuery } from "@tanstack/react-query";
import { ApiError } from "@/lib/ApiError";
import {
  getInventoryMovements,
  type GetInventoryMovementsParameters,
} from "./api";

export function useInventoryMovements(
  parameters: GetInventoryMovementsParameters,
) {
  return useQuery({
    queryKey: ["inventory-movements", "list", parameters],
    queryFn: ({ signal }) => getInventoryMovements(parameters, signal),
    staleTime: 0,
    retry: (failureCount, error) => {
      if (error instanceof ApiError && error.status < 500) {
        return false;
      }

      return failureCount < 1;
    },
  });
}
