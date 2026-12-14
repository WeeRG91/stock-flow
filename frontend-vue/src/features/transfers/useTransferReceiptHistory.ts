import { useQuery } from "@tanstack/vue-query";
import { getTransferReceiptHistory } from "./api";

export function useTransferReceiptHistory(transferId: string) {
  return useQuery({
    queryKey: ["transfers", "receipt-history", transferId],
    queryFn: ({ signal }) => getTransferReceiptHistory(transferId, signal),
    enabled: transferId.length > 0,
    staleTime: 0,
  });
}
