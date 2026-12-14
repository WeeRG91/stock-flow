import { useMutation, useQueryClient } from "@tanstack/vue-query";
import type { UpdateDraftTransferRequest } from "@/types/api";
import { ApiError } from "@/lib/ApiError";
import { updateDraftTransfer } from "./api";

export function useUpdateDraftTransfer(transferId: string) {
  const queryClient = useQueryClient();

  async function refreshTransfer() {
    await Promise.all([
      queryClient.invalidateQueries({
        queryKey: ["transfers", "detail", transferId],
      }),
      queryClient.invalidateQueries({
        queryKey: ["transfers", "list"],
      }),
    ]);
  }

  return useMutation({
    mutationFn: (request: UpdateDraftTransferRequest) =>
      updateDraftTransfer(transferId, request),
    retry: false,
    onSuccess: refreshTransfer,
    onError: async (error) => {
      if (error instanceof ApiError && error.status === 409) {
        await refreshTransfer();
      }
    },
  });
}
