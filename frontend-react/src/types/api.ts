export interface ProductDto {
  id: string;
  name: string;
  sku: string;
  description: string | null;
  isActive: boolean;
}

export interface WarehouseDto {
  id: string;
  code: string;
  name: string;
  location: string;
  isActive: boolean;
}

export interface InventoryBalanceDto {
  inventoryId: string;
  productId: string;
  productName: string;
  sku: string;
  warehouseId: string;
  warehouseName: string;
  warehouseCode: string;
  quantityOnHand: number;
  quantityReserved: number;
  quantityAvailable: number;
}

export interface GetInventoryResult {
  items: InventoryBalanceDto[];
  pageNumber: number;
  pageSize: number;
  totalCount: number;
}

export interface ReceiveStockRequest {
  productId: string;
  warehouseId: string;
  quantity: number;
}

export interface ReceiveStockResult {
  inventoryId: string;
  quantityOnHand: number;
}

export interface ApiProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  instance?: string;
  traceId?: string;
  errors?: Record<string, string[]>;
}

export interface SupplierDto {
  id: string;
  code: string;
  name: string;
  contactEmail: string;
  phoneNumber: string | null;
  isActive: boolean;
}

export interface GetSuppliersResult {
  items: SupplierDto[];
  pageNumber: number;
  pageSize: number;
  totalCount: number;
}

export interface CreateSupplierRequest {
  code: string;
  name: string;
  contactEmail: string;
  phoneNumber: string | null;
}

export interface CreateSupplierResult {
  supplierId: string;
  code: string;
  name: string;
  contactEmail: string;
  phoneNumber: string | null;
  isActive: boolean;
}

export interface UpdateSupplierRequest {
  name: string;
  contactEmail: string;
  phoneNumber: string | null;
}

export interface LoginRequest {
  email: string;
  password: string;
}

export interface UserProfileDto {
  id: string;
  email: string;
  displayName: string;
  roles: string[];
}

export interface AntiforgeryTokenResponse {
  requestToken: string;
  headerName: string;
}

export interface CurrentUserResponse extends UserProfileDto {
  capabilities: string[];
}

export type PurchaseOrderStatus = 1 | 2 | 3 | 4 | 5 | 6;

export interface PurchaseOrderSummaryDto {
  id: string;
  orderNumber: string;
  supplierCode: string;
  supplierName: string;
  warehouseCode: string;
  warehouseName: string;
  status: PurchaseOrderStatus;
  createdAt: string;
  lineCount: number;
}

export interface GetPurchaseOrdersResult {
  items: PurchaseOrderSummaryDto[];
  pageNumber: number;
  pageSize: number;
  totalCount: number;
}

export interface CreatePurchaseOrderLineRequest {
  productId: string;
  orderedQuantity: number;
  unitPrice: number;
}

export interface CreatePurchaseOrderRequest {
  supplierId: string;
  warehouseId: string;
  lines: CreatePurchaseOrderLineRequest[];
}

export interface CreatePurchaseOrderResult {
  purchaseOrderId: string;
  orderNumber: string;
  status: PurchaseOrderStatus;
  currency: string;
  totalAmount: number;
  createdAt: string;
  createdByUserId: string;
}

export interface PurchaseOrderLineDto {
  id: string;
  productId: string;
  productSku: string;
  productName: string;
  orderedQuantity: number;
  unitPrice: number;
  lineTotal: number;
  receivedQuantity: number;
  remainingQuantity: number;
}

export interface PurchaseOrderDetailsDto {
  id: string;
  orderNumber: string;
  supplierId: string;
  supplierCode: string;
  supplierName: string;
  warehouseId: string;
  warehouseCode: string;
  warehouseName: string;
  status: PurchaseOrderStatus;
  createdAt: string;
  createdByUserId: string;
  submittedAt: string | null;
  approvedAt: string | null;
  rejectedAt: string | null;
  expectedDeliveryDate: string | null;
  overdueAlert: {
    detectedAt: string;
    resolvedAt: string | null;
  } | null;
  approvedByUserId: string | null;
  rejectedByUserId: string | null;
  version: string;
  currency: string;
  lines: PurchaseOrderLineDto[];
  totalAmount: number;
}

export interface UpdateDraftPurchaseOrderRequest {
  expectedVersion: string;
  expectedDeliveryDate?: string | null;
  lines: CreatePurchaseOrderLineRequest[];
}

export interface GoodsReceiptLineDto {
  purchaseOrderLineId: string;
  receivedQuantity: number;
}

export interface ConfirmGoodsReceiptRequest {
  receiptId: string;
  expectedVersion: string;
  lines: GoodsReceiptLineDto[];
}

export interface ConfirmGoodsReceiptResult {
  receiptId: string;
  purchaseOrderId: string;
  confirmedAt: string;
  confirmedByUserId: string;
  lines: GoodsReceiptLineDto[];
}

export interface GoodsReceiptHistoryItemDto {
  receiptId: string;
  confirmedAt: string;
  lines: GoodsReceiptLineDto[];
}

export type PurchasingNotificationKind = 1 | 2 | 3;

export interface PurchasingNotificationDto {
  id: string;
  purchaseOrderId: string;
  kind: PurchasingNotificationKind;
  createdAt: string;
  readAt: string | null;
}

export interface GetPurchasingNotificationsResult {
  items: PurchasingNotificationDto[];
  pageNumber: number;
  pageSize: number;
  totalCount: number;
  unreadCount: number;
}

export type TransferStatus = 1 | 2 | 3 | 4 | 5;

export interface TransferSummaryDto {
  id: string;
  sourceWarehouseCode: string;
  sourceWarehouseName: string;
  destinationWarehouseCode: string;
  destinationWarehouseName: string;
  status: TransferStatus;
  createdAt: string;
  dispatchedAt: string | null;
  lineCount: number;
}

export interface GetTransfersResult {
  items: TransferSummaryDto[];
  pageNumber: number;
  pageSize: number;
  totalCount: number;
}

export interface TransferLineDto {
  id: string;
  productId: string;
  productSku: string;
  productName: string;
  quantity: number;
  dispatchedQuantity: number;
  receivedQuantity: number;
  inTransitQuantity: number;
}

export interface TransferDetailsDto {
  id: string;
  sourceWarehouseId: string;
  sourceWarehouseCode: string;
  sourceWarehouseName: string;
  destinationWarehouseId: string;
  destinationWarehouseCode: string;
  destinationWarehouseName: string;
  status: TransferStatus;
  createdAt: string;
  createdByUserId: string;
  dispatchedAt: string | null;
  dispatchedByUserId: string | null;
  cancelledAt: string | null;
  cancelledByUserId: string | null;
  receivedAt: string | null;
  version: string;
  lines: TransferLineDto[];
}

export interface CreateTransferLineRequest {
  productId: string;
  quantity: number;
}

export interface CreateTransferRequest {
  sourceWarehouseId: string;
  destinationWarehouseId: string;
  lines: CreateTransferLineRequest[];
}

export interface CreateTransferResult {
  transferId: string;
  status: TransferStatus;
  createdAt: string;
  createdByUserId: string;
}

export interface UpdateDraftTransferRequest {
  expectedVersion: string;
  lines: CreateTransferLineRequest[];
}

export interface ReceiveTransferLineRequest {
  transferLineId: string;
  receivedQuantity: number;
}

export interface ReceiveTransferRequest {
  receiptId: string;
  expectedVersion: string;
  lines: ReceiveTransferLineRequest[];
}

export interface ReceivedTransferLineDto {
  transferLineId: string;
  receivedQuantity: number;
}

export interface ReceiveTransferResult {
  receiptId: string;
  transferId: string;
  confirmedAt: string;
  confirmedByUserId: string;
  lines: ReceivedTransferLineDto[];
}

export interface TransferReceiptHistoryLineDto {
  transferLineId: string;
  receivedQuantity: number;
}

export interface TransferReceiptHistoryItemDto {
  receiptId: string;
  confirmedAt: string;
  confirmedByUserId: string;
  lines: TransferReceiptHistoryLineDto[];
}

export type StockReservationStatus = 1 | 2 | 3;

export interface StockReservationDto {
  reservationId: string;
  inventoryId: string;
  productId: string;
  productName: string;
  sku: string;
  warehouseId: string;
  warehouseName: string;
  warehouseCode: string;
  quantity: number;
  reference: string;
  status: StockReservationStatus;
  createdAt: string;
  createdByUserId: string;
  releasedAt: string | null;
  releasedByUserId: string | null;
  fulfilledAt: string | null;
  fulfilledByUserId: string | null;
  version: string;
}

export interface GetStockReservationsResult {
  items: StockReservationDto[];
  pageNumber: number;
  pageSize: number;
  totalCount: number;
}

export interface CreateStockReservationRequest {
  requestId: string;
  inventoryId: string;
  quantity: number;
  reference: string;
}

export interface CreateStockReservationResult {
  reservationId: string;
  inventoryId: string;
  quantity: number;
  reference: string;
  status: StockReservationStatus;
  createdAt: string;
  createdByUserId: string;
}

export interface StockReservationVersionRequest {
  expectedVersion: string;
}

export type StockCountStatus = 1 | 2 | 3 | 4 | 5;

export interface StockCountSummaryDto {
  id: string;
  warehouseId: string;
  warehouseCode: string;
  warehouseName: string;
  reference: string;
  status: StockCountStatus;
  createdAt: string;
  lineCount: number;
}

export interface GetStockCountsResult {
  items: StockCountSummaryDto[];
  pageNumber: number;
  pageSize: number;
  totalCount: number;
}

export interface StockCountLineDto {
  id: string;
  inventoryId: string;
  productId: string;
  productSku: string;
  productName: string;
  capturedQuantityOnHand: number;
  countedQuantity: number;
  variance: number;
  capturedInventoryVersion: string;
  countedAt: string;
  countedByUserId: string;
  notes: string;
  stockMovementId: string | null;
}

export interface StockCountDetailsDto {
  id: string;
  warehouseId: string;
  warehouseCode: string;
  warehouseName: string;
  reference: string;
  status: StockCountStatus;
  createdAt: string;
  createdByUserId: string;
  submittedAt: string | null;
  submittedByUserId: string | null;
  reviewedAt: string | null;
  reviewedByUserId: string | null;
  reviewReason: string | null;
  appliedAt: string | null;
  appliedByUserId: string | null;
  version: string;
  lines: StockCountLineDto[];
}

export interface CreateStockCountRequest {
  warehouseId: string;
  reference: string;
}

export interface AddStockCountLineRequest {
  expectedVersion: string;
  inventoryId: string;
  expectedInventoryVersion: string;
  countedQuantity: number;
  notes: string;
}

export interface StockCountVersionRequest {
  expectedVersion: string;
}

export interface ReviewStockCountRequest {
  expectedVersion: string;
  reason: string;
}

export interface CreateStockCountResult {
  stockCountId: string;
  warehouseId: string;
  reference: string;
  status: StockCountStatus;
  createdAt: string;
  createdByUserId: string;
}

export interface GetStockCountInventorySnapshotResult {
  stockCountId: string;
  stockCountVersion: string;
  inventoryId: string;
  productId: string;
  productSku: string;
  productName: string;
  warehouseId: string;
  quantityOnHand: number;
  quantityReserved: number;
  inventoryVersion: string;
}

export interface AddStockCountLineResult {
  stockCountId: string;
  stockCountLineId: string;
  inventoryId: string;
  capturedQuantityOnHand: number;
  countedQuantity: number;
  variance: number;
  capturedInventoryVersion: string;
  countedAt: string;
  countedByUserId: string;
}

export interface AppliedStockCountLineResult {
  stockCountLineId: string;
  inventoryId: string;
  quantityChange: number;
  quantityOnHand: number;
  quantityReserved: number;
  quantityAvailable: number;
  stockMovementId: string | null;
}

export interface ApplyStockCountResult {
  stockCountId: string;
  status: StockCountStatus;
  appliedAt: string;
  appliedByUserId: string;
  lines: AppliedStockCountLineResult[];
}

export type StockMovementType = 1 | 2 | 3;

export interface InventoryMovementDto {
  id: string;
  inventoryId: string;
  productId: string;
  productName: string;
  sku: string;
  warehouseId: string;
  warehouseName: string;
  warehouseCode: string;
  quantityChange: number;
  type: StockMovementType;
  reason: string;
  occurredAt: string;
  stockCountId: string | null;
  stockCountLineId: string | null;
  actorUserId: string | null;
  goodsReceiptId: string | null;
  purchaseOrderId: string | null;
  transferId: string | null;
  transferReceiptId: string | null;
  stockReservationId: string | null;
}

export interface GetInventoryMovementsResult {
  items: InventoryMovementDto[];
  pageNumber: number;
  pageSize: number;
  totalCount: number;
}

export type ReconciliationStatus = 1 | 2 | 3;

export interface InventoryReconciliationDto {
  inventoryId: string;
  productId: string;
  productName: string;
  sku: string;
  warehouseId: string;
  warehouseName: string;
  warehouseCode: string;
  quantityOnHand: number;
  quantityReserved: number;
  activeReservationQuantity: number;
  recordedMovementCount: number;
  recordedMovementQuantityChange: number;
  quantityAvailable: number;
  reservationDifference: number;
  reservationStatus: ReconciliationStatus;
  movementHistoryStatus: ReconciliationStatus;
}

export interface GetInventoryReconciliationResult {
  items: InventoryReconciliationDto[];
  pageNumber: number;
  pageSize: number;
  totalCount: number;
}

export interface OutstandingTransferLineDto {
  transferId: string;
  transferLineId: string;
  productId: string;
  productSku: string;
  productName: string;
  sourceWarehouseId: string;
  sourceWarehouseCode: string;
  sourceWarehouseName: string;
  destinationWarehouseId: string;
  destinationWarehouseCode: string;
  destinationWarehouseName: string;
  dispatchedQuantity: number;
  receivedQuantity: number;
  dispatchedAt: string | null;
  dispatchedByUserId: string | null;
  inTransitQuantity: number;
}

export interface GetOutstandingTransfersResult {
  items: OutstandingTransferLineDto[];
  pageNumber: number;
  pageSize: number;
  totalCount: number;
}
