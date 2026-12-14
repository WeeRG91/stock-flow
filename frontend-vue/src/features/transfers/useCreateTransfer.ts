import { useMutation, useQueryClient } from "@tanstack/vue-query";
import { createTransfer } from "./api";

export function useCreateTransfer() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: createTransfer,
    retry: false,
    onSuccess: async () => {
      await queryClient.invalidateQueries({
        queryKey: ["transfers", "list"],
      });
    },
  });
}
