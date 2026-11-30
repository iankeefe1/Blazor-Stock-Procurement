namespace StockApp.Data.Entities
{
    public class AppParameter
    {
        public int Id { get; set; }
        public string Code { get; set; } = "";
        public string Name { get; set; } = "";
        public string? Description { get; set; }
        public bool IsEditable { get; set; } = true;   // false: data parameter (header) tidak bisa diubah
        public bool IsAddable { get; set; } = true;    // false: nilai baru tidak bisa ditambah
        public bool IsEditableChild { get; set; } = true; // false: nilai yang ada tidak bisa diubah
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? UpdatedBy { get; set; }

        public List<AppParameterValue> Values { get; set; } = new();
    }

    public class AppParameterValue
    {
        public int Id { get; set; }
        public string Code { get; set; } = "";            // kode parameter + urutan, mis. PASS0001
        public int ParameterId { get; set; }
        public AppParameter Parameter { get; set; } = null!;
        public string Value { get; set; } = "";
        public string? Label { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? UpdatedBy { get; set; }
    }
}