import { type HistoryPage } from "@/types/inventory";
import { api, post } from "@/api/client";

export const getHistory = (page: number) => api<HistoryPage>(`/history?page=${page}`);
export const confirmPreview = (id: string) => post<{ deletedCount: number }>(`/previews/${id}/confirm`);
export const cancelPreview = (id: string) => post(`/previews/${id}/cancel`);
export const restoreRows = (batchId: string, lineId?: number) =>
  post<{ restoredCount: number }>(
    `/history/${batchId}${lineId === undefined ? "" : `/lines/${lineId}`}/restore`,
  );
