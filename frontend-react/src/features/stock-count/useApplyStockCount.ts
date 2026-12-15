import { useMutation, useQueryClient } from "@tanstack/react-query";
import { applyStockCount } from "./api";
import { ApiError } from "@/lib/ApiError";

type ApplyVariables = {
  stockCountId: string;
  expectedVersion: string;
};

export function useApplyStockCount() {
  const queryClient = useQueryClient();

  async function refreshQueries() {
    await Promise.all([
      queryClient.invalidateQueries({
        queryKey: ["stock-counts"],
      }),
      queryClient.invalidateQueries({
        queryKey: ["inventory"],
      }),
      queryClient.invalidateQueries({
        queryKey: ["stock-reservations"],
      }),
    ]);
  }

  return useMutation({
    mutationFn: ({ stockCountId, expectedVersion }: ApplyVariables) =>
      applyStockCount(stockCountId, { expectedVersion }),
    retry: false,
    onSuccess: refreshQueries,
    onError: async (error) => {
      if (error instanceof ApiError && error.status === 409) {
        await refreshQueries();
      }
    },
  });
}
