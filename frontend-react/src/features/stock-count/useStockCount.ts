import { useQuery } from "@tanstack/react-query";
import { getStockCountById } from "./api";
import { ApiError } from "@/lib/ApiError";

export function useStockCount(stockCountId: string) {
  return useQuery({
    queryKey: ["stock-counts", "detail", stockCountId],
    queryFn: ({ signal }) => getStockCountById(stockCountId, signal),
    enabled: stockCountId.length > 0,
    staleTime: 0,
    retry: (failureCount, error) => {
      if (error instanceof ApiError && error.status < 500) {
        return false;
      }

      return failureCount < 1;
    },
  });
}
