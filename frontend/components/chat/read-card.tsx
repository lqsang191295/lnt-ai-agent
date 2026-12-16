import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { type ChatRead } from "@/types/chat";
import { DataTable } from "@/components/shared/data-table";
import { PolicySources } from "@/components/knowledge/policy-sources";

export function ReadCard({
  reply,
  busy,
  onPage,
}: {
  reply: ChatRead;
  busy: boolean;
  onPage: (page: number) => void;
}) {
  const result = reply.result;
  return (
    <Card size="sm" role="region" aria-label="Kết quả tra cứu">
      <CardHeader>
        <CardTitle>{result.table}</CardTitle>
        <p className="text-sm text-muted-foreground">
          {result.filters.join(" · ") || "Toàn bộ dữ liệu"}
        </p>
      </CardHeader>
      <CardContent>
        {result.totalCount != null ? (
          <p className="text-base">
            <strong className="tabular-nums">{BigInt(result.totalCount).toLocaleString("vi-VN")}</strong>{" "}
            {result.filters.length ? "dòng khớp điều kiện" : "dòng trong bảng"}
          </p>
        ) : result.rows.length ? (
          <DataTable columns={result.columns} rows={result.rows} />
        ) : (
          <p className="text-muted-foreground">Không tìm thấy dòng nào khớp điều kiện.</p>
        )}
        {(result.page > 1 || result.hasMore) && (
          <div className="mt-3 flex items-center justify-end gap-2">
            <Button
              variant="outline"
              size="sm"
              disabled={result.page <= 1 || busy}
              onClick={() => onPage(result.page - 1)}
            >
              Trang trước
            </Button>
            <span>Trang {result.page}</span>
            <Button
              variant="outline"
              size="sm"
              disabled={!result.hasMore || busy}
              onClick={() => onPage(result.page + 1)}
            >
              Trang sau
            </Button>
          </div>
        )}
        <PolicySources sources={reply.sources} />
      </CardContent>
    </Card>
  );
}
