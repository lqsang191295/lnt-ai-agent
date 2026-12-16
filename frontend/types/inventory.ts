export type Line = {
  id: number;
  itemName: string | null;
  quantity: number | null;
  unit: string | null;
  soPhieu: string | null;
  gioiTinh: string | null;
  ngay: string | null;
};
export type DeletedLine = Line & {
  restoredAt: string | null;
  restoredBy: string | null;
};
export type Preview = {
  previewId: string;
  code: string | null;
  table: string;
  filter: string;
  expiresAt: string;
  rows: Line[];
};
export type Batch = {
  id: string;
  code: string;
  table: string;
  filter: string | null;
  request: string;
  deletedAt: string;
  deletedBy: string;
  rows: DeletedLine[];
};
export type HistoryPage = { page: number; hasMore: boolean; batches: Batch[] };
export type ReadResult = {
  table: string;
  columns: string[];
  rows: (string | null)[][];
  filters: string[];
  page: number;
  hasMore: boolean;
  totalCount?: string | null;
};
