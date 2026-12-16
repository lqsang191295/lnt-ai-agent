import { useState } from "react";
import { toast } from "sonner";
import { type DeletedLine, type Batch, type HistoryPage } from "@/types/inventory";
import { errorText } from "@/api/client";
import { getHistory, restoreRows } from "@/api/inventory";

export function useHistory(setBusy: (value: string | null) => void) {
  const [historyOpen, setHistoryOpen] = useState(false);
  const [history, setHistory] = useState<HistoryPage | null>(null);
  const [historyError, setHistoryError] = useState("");
  async function loadHistory(page: number) {
    try {
      setHistory(await getHistory(page));
      setHistoryError("");
    } catch (error) {
      setHistoryError(errorText(error));
    }
  }
  async function restore(batch: Batch, line?: DeletedLine) {
    setBusy("history");
    try {
      const result = await restoreRows(batch.id, line?.id);
      toast.success(`Đã khôi phục ${result.restoredCount} dòng.`);
      await loadHistory(history?.page ?? 1);
    } catch (error) {
      toast.error(errorText(error));
    } finally {
      setBusy(null);
    }
  }
  return { history, historyOpen, setHistoryOpen, historyError, loadHistory, restore };
}
export type HistoryState = ReturnType<typeof useHistory>;
