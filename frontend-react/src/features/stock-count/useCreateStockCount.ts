import { useMutation, useQueryClient } from "@tanstack/react-query";
import { createStockCount } from "./api";

export function useCreateStockCount() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: createStockCount,
    retry: false,
    onSuccess: async () => {
      await queryClient.invalidateQueries({
        queryKey: ["stock-counts"],
      });
    },
  });
}
