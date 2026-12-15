import type { ReviewStockCountRequest } from "@/types/api";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { approveStockCount, rejectStockCount } from "./api";
import { ApiError } from "@/lib/ApiError";

type ReviewVariables = {
  stockCountId: string;
  decision: "approve" | "reject";
  request: ReviewStockCountRequest;
};

export function useReviewStockCount() {
  const queryClient = useQueryClient();

  async function refreshCounts() {
    await queryClient.invalidateQueries({
      queryKey: ["stock-counts"],
    });
  }

  return useMutation({
    mutationFn: ({ stockCountId, decision, request }: ReviewVariables) => {
      const review =
        decision === "approve" ? approveStockCount : rejectStockCount;

      return review(stockCountId, request);
    },
    retry: false,
    onSuccess: refreshCounts,
    onError: async (error) => {
      if (error instanceof ApiError && error.status === 409) {
        await refreshCounts();
      }
    },
  });
}
