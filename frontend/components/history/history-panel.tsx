import { Button } from "@/components/ui/button";
import { History, RotateCcw } from "lucide-react";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { Badge } from "@/components/ui/badge";
import { Accordion, AccordionContent, AccordionItem, AccordionTrigger } from "@/components/ui/accordion";
import { dates, lineCells, lineHeaders } from "@/lib/format";
import { type HistoryState } from "@/hooks/use-history";
import { DataTable } from "@/components/shared/data-table";
import { Panel } from "@/components/shared/panel";

export function HistoryPanel({ state, busy }: { state: HistoryState; busy: string | null }) {
  const { history, historyOpen, setHistoryOpen, loadHistory, historyError, restore } = state;
  return (
    <Panel
      title="Lịch sử thao tác"
      description="Xem và khôi phục các lượt xóa đã xác nhận."
      icon={<History />}
      open={historyOpen}
      onOpenChange={(open) => {
        setHistoryOpen(open);
        if (open) void loadHistory(history?.page ?? 1);
      }}
    >
      <div className="mb-3 flex justify-end">
        <Button
          variant="outline"
          size="sm"
          disabled={Boolean(busy)}
          onClick={() => loadHistory(history?.page ?? 1)}
        >
          <RotateCcw />
          Tải lại
        </Button>
      </div>
      {historyError && (
        <Alert variant="destructive">
          <AlertDescription>{historyError}</AlertDescription>
        </Alert>
      )}
      {!history && !historyError && (
        <p role="status" className="p-2 text-muted-foreground">
          Đang tải lịch sử…
        </p>
      )}
      {history?.batches.length === 0 && (
        <p className="p-2 text-muted-foreground">Chưa có lượt xóa nào.</p>
      )}
      <Accordion type="single" collapsible>
        {history?.batches.map((batch) => {
          const remaining = batch.rows.filter((line) => !line.restoredAt).length;
          return (
            <AccordionItem key={batch.id} value={batch.id}>
              <AccordionTrigger className="text-left">
                <span className="grid gap-1">
                  <span>{batch.code ? `Phiếu ${batch.code}` : batch.table}</span>
                  <span className="text-xs font-normal text-muted-foreground">
                    {dates.format(new Date(batch.deletedAt))} · {batch.deletedBy}
                  </span>
                </span>
                <Badge variant="secondary">{remaining ? `Còn ${remaining} dòng` : "Đã khôi phục"}</Badge>
              </AccordionTrigger>
              <AccordionContent className="min-w-0">
                <p className="mb-2 wrap-break-word text-muted-foreground">{batch.request}</p>
                {remaining > 0 && (
                  <Button
                    className="mb-2"
                    variant="outline"
                    size="sm"
                    disabled={Boolean(busy)}
                    onClick={() => restore(batch)}
                  >
                    <RotateCcw />
                    Khôi phục cả lượt
                  </Button>
                )}
                <DataTable
                  columns={[...lineHeaders(Boolean(batch.code)), "Khôi phục"]}
                  rows={batch.rows.map((line) => [
                    ...lineCells(line, Boolean(batch.code)),
                    line.restoredAt ? (
                      `${dates.format(new Date(line.restoredAt))} · ${line.restoredBy}`
                    ) : (
                      <Button
                        variant="ghost"
                        size="sm"
                        aria-label={`Khôi phục dòng ${line.id}`}
                        disabled={Boolean(busy)}
                        onClick={() => restore(batch, line)}
                      >
                        Khôi phục
                      </Button>
                    ),
                  ])}
                />
              </AccordionContent>
            </AccordionItem>
          );
        })}
      </Accordion>
      {history && (history.hasMore || history.page > 1) && (
        <div className="mt-3 flex items-center justify-end gap-2">
          <Button
            variant="outline"
            size="sm"
            disabled={history.page <= 1 || Boolean(busy)}
            onClick={() => loadHistory(history.page - 1)}
          >
            Trước
          </Button>
          <span>Trang {history.page}</span>
          <Button
            variant="outline"
            size="sm"
            disabled={!history.hasMore || Boolean(busy)}
            onClick={() => loadHistory(history.page + 1)}
          >
            Sau
          </Button>
        </div>
      )}
    </Panel>
  );
}
