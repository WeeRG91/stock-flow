import { apiRequest } from "@/lib/apiClient";
import type {
  GetInventoryMovementsResult,
  GetInventoryReconciliationResult,
  GetOutstandingTransfersResult,
  StockMovementType,
} from "@/types/api";

export interface GetInventoryMovementsParameters {
  pageNumber: number;
  pageSize: number;
  productId?: string;
  warehouseId?: string;
  type?: StockMovementType;
  from?: string;
  to?: string;
}

export interface GetInventoryReconciliationParameters {
  pageNumber: number;
  pageSize: number;
  productId?: string;
  warehouseId?: string;
}

export interface GetOutstandingTransfersParameters {
  pageNumber: number;
  pageSize: number;
  productId?: string;
  warehouseId?: string;
}

export function getInventoryMovements(
  parameters: GetInventoryMovementsParameters,
  signal?: AbortSignal,
): Promise<GetInventoryMovementsResult> {
  const query = new URLSearchParams({
    pageNumber: String(parameters.pageNumber),
    pageSize: String(parameters.pageSize),
  });

  if (parameters.productId) {
    query.set("productId", parameters.productId);
  }

  if (parameters.warehouseId) {
    query.set("warehouseId", parameters.warehouseId);
  }

  if (parameters.type !== undefined) {
    query.set("type", String(parameters.type));
  }

  if (parameters.from) {
    query.set("from", parameters.from);
  }

  if (parameters.to) {
    query.set("to", parameters.to);
  }

  return apiRequest<GetInventoryMovementsResult>(
    `/api/inventory/movements?${query.toString()}`,
    { signal },
  );
}

export function getInventoryReconciliation(
  parameters: GetInventoryReconciliationParameters,
  signal?: AbortSignal,
): Promise<GetInventoryReconciliationResult> {
  const query = new URLSearchParams({
    pageNumber: String(parameters.pageNumber),
    pageSize: String(parameters.pageSize),
  });

  if (parameters.productId) {
    query.set("productId", parameters.productId);
  }

  if (parameters.warehouseId) {
    query.set("warehouseId", parameters.warehouseId);
  }

  return apiRequest<GetInventoryReconciliationResult>(
    `/api/inventory/reconciliation?${query.toString()}`,
    { signal },
  );
}

export function getOutstandingTransfers(
  parameters: GetOutstandingTransfersParameters,
  signal?: AbortSignal,
): Promise<GetOutstandingTransfersResult> {
  const query = new URLSearchParams({
    pageNumber: String(parameters.pageNumber),
    pageSize: String(parameters.pageSize),
  });

  if (parameters.productId) {
    query.set("productId", parameters.productId);
  }

  if (parameters.warehouseId) {
    query.set("warehouseId", parameters.warehouseId);
  }

  return apiRequest<GetOutstandingTransfersResult>(
    `/api/inventory/outstanding-transfers?${query.toString()}`,
    { signal },
  );
}
