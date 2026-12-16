import { Label } from "@/components/ui/label";
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select";
import { type SetupForm } from "@/hooks/use-setup-form";

export function SqlStep({ form }: { form: SetupForm }) {
  const { draft, busy, updateSource, sql } = form;
  return (
    <div className="setup-fields">
      <div className="grid gap-2">
        <Label htmlFor="setup-sql-source">Nguồn SQL Server test</Label>
        <Select value={draft.sqlSource} disabled={busy} onValueChange={updateSource}>
          <SelectTrigger id="setup-sql-source" className="w-full">
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            {draft.sqlSources.map((item) => (
              <SelectItem key={item.id} value={item.id}>
                {item.id === "default" ? "Nguồn mặc định" : item.id} · {item.server}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
      </div>
      <dl className="setup-summary">
        <div>
          <dt>Cơ sở dữ liệu test</dt>
          <dd>{sql.database}</dd>
        </div>
        <div>
          <dt>Công cụ MCP tích hợp</dt>
          <dd>Kiểm tra kết nối · Xem trước theo mã hoặc điều kiện</dd>
        </div>
      </dl>
      <p className="field-hint">
        Chọn nguồn test đã khai báo ở backend. MCP đọc phiếu, còn ứng dụng xử lý xác nhận xóa và khôi
        phục.
      </p>
    </div>
  );
}
