import { useQuery } from "@tanstack/react-query";
import { getStockCounts, type GetStockCountsParameters } from "./api";
import { ApiError } from "@/lib/ApiError";

export function useStockCounts(parameters: GetStockCountsParameters) {
  return useQuery({
    queryKey: ["stock-counts", "list", parameters],
    queryFn: ({ signal }) => getStockCounts(parameters, signal),
    staleTime: 0,
    retry: (failureCount, error) => {
      if (error instanceof ApiError && error.status < 500) {
        return false;
      }

      return failureCount < 1;
    },
  });
}
