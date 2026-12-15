import type { AddStockCountLineRequest } from "@/types/api";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { addStockCountLine } from "./api";
import { ApiError } from "@/lib/ApiError";

type AddLineVariables = {
  stockCountId: string;
  request: AddStockCountLineRequest;
};

export function useAddStockCountLine() {
  const queryClient = useQueryClient();

  async function refreshCounts() {
    await queryClient.invalidateQueries({
      queryKey: ["stock-counts"],
    });
  }

  return useMutation({
    mutationFn: ({ stockCountId, request }: AddLineVariables) =>
      addStockCountLine(stockCountId, request),
    retry: false,
    onSuccess: refreshCounts,
    onError: async (error) => {
      if (error instanceof ApiError && error.status === 409) {
        await refreshCounts();
      }
    },
  });
}
