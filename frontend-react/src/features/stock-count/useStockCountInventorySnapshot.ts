import { useMutation } from "@tanstack/react-query";
import { getStockCountInventorySnapshot } from "./api";

type SnapshotVariables = {
  stockCountId: string;
  inventoryId: string;
};

export function useStockCountInventorySnapshot() {
  return useMutation({
    mutationFn: ({ stockCountId, inventoryId }: SnapshotVariables) =>
      getStockCountInventorySnapshot(stockCountId, inventoryId),
    retry: false,
  });
}
