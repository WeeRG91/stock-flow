import { useQuery } from "@tanstack/react-query";
import {
  getOutstandingTransfers,
  type GetOutstandingTransfersParameters,
} from "./api";
import { ApiError } from "@/lib/ApiError";

export function useOutstandingTransfers(
  parameters: GetOutstandingTransfersParameters,
) {
  return useQuery({
    queryKey: ["outstanding-transfers", "list", parameters],
    queryFn: ({ signal }) => getOutstandingTransfers(parameters, signal),
    staleTime: 0,
    retry: (failureCount, error) => {
      if (error instanceof ApiError && error.status < 500) {
        return false;
      }

      return failureCount < 1;
    },
  });
}
