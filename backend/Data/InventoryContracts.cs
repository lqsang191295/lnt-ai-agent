record DeletePreview(DeleteSelection Selection, string Request, IReadOnlyList<VersionedLine> Rows, Guid? Revision);
record InventoryLine(int Id, string? ItemName, int? Quantity, string? Unit,
    string? SoPhieu = null, string? GioiTinh = null, DateTime? Ngay = null);
record VersionedLine(InventoryLine Line, byte[] Version);
record DeletedLine(int Id, string? ItemName, int? Quantity, string? Unit, DateTime? RestoredAt, string? RestoredBy,
    string? SoPhieu = null, string? GioiTinh = null, DateTime? Ngay = null);
record DeleteBatch(Guid Id, string Code, string Request, DateTime DeletedAt, string DeletedBy, List<DeletedLine> Rows,
    string Table, string? Filter);
record HistoryPage(int Page, bool HasMore, IEnumerable<DeleteBatch> Batches);
