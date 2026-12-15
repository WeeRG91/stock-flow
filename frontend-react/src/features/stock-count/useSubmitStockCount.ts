import { useMutation, useQueryClient } from "@tanstack/react-query";
import { submitStockCount } from "./api";
import { ApiError } from "@/lib/ApiError";

type SubmitVariables = {
  stockCountId: string;
  expectedVersion: string;
};

export function useSubmitStockCount() {
  const queryClient = useQueryClient();

  async function refreshCounts() {
    await queryClient.invalidateQueries({
      queryKey: ["stock-counts"],
    });
  }

  return useMutation({
    mutationFn: ({ stockCountId, expectedVersion }: SubmitVariables) =>
      submitStockCount(stockCountId, { expectedVersion }),
    retry: false,
    onSuccess: refreshCounts,
    onError: async (error) => {
      if (error instanceof ApiError && error.status === 409) {
        await refreshCounts();
      }
    },
  });
}
