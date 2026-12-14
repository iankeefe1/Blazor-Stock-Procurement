namespace StockApp.Data.Entities
{
    /// <summary>Purchase order header. Statuses: Draft, Approved, Partially Received, Closed, Cancelled.</summary>
    public class PurchaseOrder
    {
        public int Id { get; set; }
        public string PoNumber { get; set; } = "";

        public int SupplierId { get; set; }
        public Supplier Supplier { get; set; } = null!;

        public DateTime OrderDate { get; set; }            // date only
        public DateTime? ExpectedDate { get; set; }        // date only: promised delivery date (used for the late penalty)

        public string OrderType { get; set; } = "Goods";   // Goods, Service
        public bool IncludeVat { get; set; }
        public decimal VatPercent { get; set; }            // copied from parameter VATPCT when saved; 0 if no VAT

        public string Status { get; set; } = "Draft";
        public string? Notes { get; set; }

        public string? ApprovedBy { get; set; }
        public DateTime? ApprovedAt { get; set; }          // UTC
        public string? CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; }            // UTC
        public string? UpdatedBy { get; set; }
        public DateTime? UpdatedAt { get; set; }           // UTC

        public List<PurchaseOrderLine> Lines { get; set; } = [];
    }

    public class PurchaseOrderLine
    {
        public int Id { get; set; }
        public int PurchaseOrderId { get; set; }
        public PurchaseOrder PurchaseOrder { get; set; } = null!;

        public int? ItemId { get; set; }                   // null for a Service line
        public Item? Item { get; set; }
        public string? Description { get; set; }           // required for a Service line

        public decimal Quantity { get; set; }
        public decimal UnitPrice { get; set; }
    }
}