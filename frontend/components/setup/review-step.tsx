import { Checkbox } from "@/components/ui/checkbox";
import { Label } from "@/components/ui/label";
import { type SetupForm } from "@/hooks/use-setup-form";

export function ReviewStep({ form }: { form: SetupForm }) {
  const { initial, provider, draft, sql, busy, review, setReview } = form;
  return (
    <div className="setup-fields">
      <dl className="setup-summary">
        <div>
          <dt>Mô hình</dt>
          <dd>
            {provider.name} · {draft.model}
          </dd>
        </div>
        <div>
          <dt>Tài liệu</dt>
          <dd>{draft.documents.length ? `${draft.documents.length} tài liệu` : "Chưa thêm tài liệu"}</dd>
        </div>
        <div>
          <dt>Nguồn dữ liệu</dt>
          <dd>
            {sql.server} · {sql.database} · MCP
          </dd>
        </div>
      </dl>
      {!initial.ready && (
        <Label className="check-label" htmlFor="setup-review">
          <Checkbox
            id="setup-review"
            checked={review}
            disabled={busy}
            onCheckedChange={(checked) => setReview(checked === true)}
          />
          <span>
            Tôi đã kiểm tra cấu hình. Mỗi lượt xóa cần xem trước và xác nhận, có lịch sử để khôi phục.
          </span>
        </Label>
      )}
    </div>
  );
}
