namespace StockFlow.Application.Authorization
{
    public static class StockFlowPolicies
    {
        public const string CatalogRead = "Catalog.Read";
        public const string InventoryRead = "Inventory.Read";
        public const string InventoryReceive = "Inventory.Receive";
        public const string SuppliersRead = "Suppliers.Read";
        public const string SuppliersManage = "Suppliers.Manage";
        public const string BackgroundJobsManage = "BackgroundJobs.Manage";
        public const string PurchaseOrdersRead = "PurchaseOrders.Read";
        public const string PurchaseOrdersManage = "PurchaseOrders.Manage";
        public const string PurchaseOrdersApprove = "PurchaseOrders.Approve";
        public const string TransfersManage = "Transfers.Manage";
        public const string TransfersDispatch = "Transfers.Dispatch";
        public const string TransfersReceive = "Transfers.Receive";
        public const string TransfersRead = "Transfers.Read";
        public const string StockReservationsManage = "StockReservations.Manage";
        public const string StockReservationsFulfill = "StockReservations.Fulfill";
        public const string StockCountsRead = "StockCounts.Read";
        public const string StockCountsManage = "StockCounts.Manage";
        public const string StockCountsSubmit = "StockCounts.Submit";
        public const string StockCountsReview = "StockCounts.Review";
        public const string StockCountsApply = "StockCounts.Apply";
    }
}
