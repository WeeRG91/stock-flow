import { useQuery } from "@tanstack/react-query";
import {
  getInventoryReconciliation,
  type GetInventoryReconciliationParameters,
} from "./api";
import { ApiError } from "@/lib/ApiError";

export function useInventoryReconciliation(
  parameters: GetInventoryReconciliationParameters,
) {
  return useQuery({
    queryKey: ["inventory-reconciliation", "list", parameters],
    queryFn: ({ signal }) => getInventoryReconciliation(parameters, signal),
    staleTime: 0,
    retry: (failureCount, error) => {
      if (error instanceof ApiError && error.status < 500) {
        return false;
      }

      return failureCount < 1;
    },
  });
}
