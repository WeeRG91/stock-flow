import { apiRequest } from "@/lib/apiClient";
import type {
  AddStockCountLineRequest,
  AddStockCountLineResult,
  ApplyStockCountResult,
  CreateStockCountRequest,
  CreateStockCountResult,
  GetStockCountInventorySnapshotResult,
  GetStockCountsResult,
  ReviewStockCountRequest,
  StockCountDetailsDto,
  StockCountStatus,
  StockCountVersionRequest,
} from "@/types/api";

export interface GetStockCountsParameters {
  pageNumber: number;
  pageSize: number;
  status?: StockCountStatus;
  search?: string;
  warehouseId?: string;
}

export function getStockCounts(
  {
    pageNumber,
    pageSize,
    status,
    search,
    warehouseId,
  }: GetStockCountsParameters,
  signal?: AbortSignal,
): Promise<GetStockCountsResult> {
  const query = new URLSearchParams({
    pageNumber: String(pageNumber),
    pageSize: String(pageSize),
  });

  if (status !== undefined) {
    query.set("status", String(status));
  }

  if (search) {
    query.set("search", search);
  }

  if (warehouseId) {
    query.set("warehouseId", warehouseId);
  }

  return apiRequest<GetStockCountsResult>(
    `/api/stock-counts?${query.toString()}`,
    { signal },
  );
}

export function getStockCountById(
  stockCountId: string,
  signal?: AbortSignal,
): Promise<StockCountDetailsDto> {
  return apiRequest<StockCountDetailsDto>(
    `/api/stock-counts/${encodeURIComponent(stockCountId)}`,
    { signal },
  );
}

export function getStockCountInventorySnapshot(
  stockCountId: string,
  inventoryId: string,
  signal?: AbortSignal,
): Promise<GetStockCountInventorySnapshotResult> {
  const count = encodeURIComponent(stockCountId);
  const inventory = encodeURIComponent(inventoryId);

  return apiRequest<GetStockCountInventorySnapshotResult>(
    `/api/stock-counts/${count}/inventory/${inventory}/snapshot`,
    {
      signal,
      cache: "no-store",
    },
  );
}

export function createStockCount(
  request: CreateStockCountRequest,
): Promise<CreateStockCountResult> {
  return apiRequest<CreateStockCountResult>("/api/stock-counts", {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(request),
  });
}

export function addStockCountLine(
  stockCountId: string,
  request: AddStockCountLineRequest,
): Promise<AddStockCountLineResult> {
  return apiRequest<AddStockCountLineResult>(
    `/api/stock-counts/${encodeURIComponent(stockCountId)}/lines`,
    {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(request),
    },
  );
}

export function removeStockCountLine(
  stockCountId: string,
  lineId: string,
  request: StockCountVersionRequest,
): Promise<void> {
  const count = encodeURIComponent(stockCountId);
  const line = encodeURIComponent(lineId);

  return apiRequest<void>(`/api/stock-counts/${count}/lines/${line}/remove`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(request),
  });
}

export function submitStockCount(
  stockCountId: string,
  request: StockCountVersionRequest,
): Promise<void> {
  return apiRequest<void>(
    `/api/stock-counts/${encodeURIComponent(stockCountId)}/submit`,
    {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(request),
    },
  );
}

export function approveStockCount(
  stockCountId: string,
  request: ReviewStockCountRequest,
): Promise<void> {
  return apiRequest<void>(
    `/api/stock-counts/${encodeURIComponent(stockCountId)}/approve`,
    {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(request),
    },
  );
}

export function rejectStockCount(
  stockCountId: string,
  request: ReviewStockCountRequest,
): Promise<void> {
  return apiRequest<void>(
    `/api/stock-counts/${encodeURIComponent(stockCountId)}/reject`,
    {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(request),
    },
  );
}

export function applyStockCount(
  stockCountId: string,
  request: StockCountVersionRequest,
): Promise<ApplyStockCountResult> {
  return apiRequest<ApplyStockCountResult>(
    `/api/stock-counts/${encodeURIComponent(stockCountId)}/apply`,
    {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(request),
    },
  );
}
