import { Trash2 } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { Badge } from "@/components/ui/badge";
import { type ChatPreview } from "@/types/chat";
import { dates, lineCells, lineHeaders } from "@/lib/format";
import { DataTable } from "@/components/shared/data-table";
import { PolicySources } from "@/components/knowledge/policy-sources";

export function PreviewCard({
  reply,
  busy,
  onDecision,
}: {
  reply: ChatPreview;
  busy: boolean;
  onDecision: (confirm: boolean) => void;
}) {
  const preview = reply.preview;
  return (
    <Card size="sm" role="region" aria-label="Xem trước khi xóa">
      <CardHeader>
        <div className="flex flex-wrap items-center justify-between gap-2">
          <CardTitle>{preview.code ? `Phiếu ${preview.code}` : preview.table}</CardTitle>
          <Badge variant="outline">Chờ xác nhận</Badge>
        </div>
        <p className="text-sm text-muted-foreground">
          {preview.filter} · Hết hạn {dates.format(new Date(preview.expiresAt))}
        </p>
      </CardHeader>
      <CardContent>
        <DataTable
          columns={lineHeaders(Boolean(preview.code))}
          rows={preview.rows.map((line) => lineCells(line, Boolean(preview.code)))}
        />
        <PolicySources sources={reply.sources} />
        <div className="mt-3 flex justify-end gap-2">
          <Button variant="outline" size="sm" disabled={busy} onClick={() => onDecision(false)}>
            Hủy
          </Button>
          <Button variant="destructive" size="sm" disabled={busy} onClick={() => onDecision(true)}>
            <Trash2 />
            Xác nhận xóa {preview.rows.length} dòng
          </Button>
        </div>
      </CardContent>
    </Card>
  );
}
