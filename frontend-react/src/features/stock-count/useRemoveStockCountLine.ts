import { useMutation, useQueryClient } from "@tanstack/react-query";
import { removeStockCountLine } from "./api";
import { ApiError } from "@/lib/ApiError";

type RemoveLineVariables = {
  stockCountId: string;
  lineId: string;
  expectedVersion: string;
};

export function useRemoveStockCountLine() {
  const queryClient = useQueryClient();

  async function refreshCounts() {
    await queryClient.invalidateQueries({
      queryKey: ["stock-counts"],
    });
  }

  return useMutation({
    mutationFn: ({
      stockCountId,
      lineId,
      expectedVersion,
    }: RemoveLineVariables) =>
      removeStockCountLine(stockCountId, lineId, { expectedVersion }),
    retry: false,
    onSuccess: refreshCounts,
    onError: async (error) => {
      if (error instanceof ApiError && error.status === 409) {
        await refreshCounts();
      }
    },
  });
}
