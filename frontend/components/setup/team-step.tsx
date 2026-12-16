import { Plus, Trash2 } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Textarea } from "@/components/ui/textarea";
import { Checkbox } from "@/components/ui/checkbox";
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select";
import type { SetupForm } from "@/hooks/use-setup-form";
import { useTeamEditor } from "@/hooks/use-team-editor";
import type { AgentProfile } from "@/types/setup";

const tools = [
  ["read_test_table", "Đọc bảng"],
  ["count_rows", "Đếm dòng"],
  ["preview_inventory_receipt", "Xem trước xóa"],
];
function toggle(list: string[], item: string) {
  return list.includes(item) ? list.filter((v) => v !== item) : [...list, item];
}
export function TeamStep({ form }: { form: SetupForm }) {
  const {
    team,
    selected,
    choose,
    permissions,
    setPermissions,
    files,
    agent,
    modelId,
    models,
    update,
    add,
    remove,
  } = useTeamEditor(form);
  if (!team) return <p>Hãy khởi động lại backend để tải cấu hình Router.</p>;
  const cloud = [team.routerModelId, ...team.agents.filter((a) => a.enabled).map((a) => a.modelId)].some(
    (id) => id && !id.startsWith("local|"),
  );
  return (
    <fieldset disabled={form.busy} className="setup-fields team-fields min-w-0">
      <div className="flex items-center gap-2">
        <Select value={selected} onValueChange={choose}>
          <SelectTrigger className="min-w-0 flex-1" aria-label="Chọn Agent">
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value="router">Router · Phân loại câu hỏi</SelectItem>
            {team.agents.map((a) => (
              <SelectItem key={a.id} value={"agent:" + a.id}>
                {a.name || "Chưa đặt tên"}
                {!a.enabled ? " · Tắt" : ""}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
        <Button variant="outline" onClick={add} aria-label="Thêm Agent">
          <Plus />
          <span className="hidden sm:inline">Thêm Agent</span>
        </Button>
        {agent && (
          <Button
            variant="ghost"
            aria-label="Gỡ Agent"
            disabled={team.agents.length === 1}
            onClick={remove}
          >
            <Trash2 />
          </Button>
        )}
      </div>
      {agent && (
        <div className="flex gap-2 items-center">
          <Input
            className="min-w-0 flex-1"
            aria-label="Tên Agent"
            value={agent.name}
            onChange={(e) => update({ name: e.target.value })}
          />
          <Label>
            <Checkbox checked={agent.enabled} onCheckedChange={(v) => update({ enabled: v === true })} />
            Bật
          </Label>
          <Button variant="outline" onClick={() => setPermissions(!permissions)}>
            {permissions ? "Nhiệm vụ" : "Phân quyền"}
          </Button>
        </div>
      )}
      {agent && permissions ? (
        <>
          <Label htmlFor="scope">Kho quy trình (RAG)</Label>
          <Select
            value={agent.rag}
            onValueChange={(v) => update({ rag: v as AgentProfile["rag"], documentIds: [] })}
          >
            <SelectTrigger id="scope" className="w-full">
              <SelectValue />
            </SelectTrigger>
            <SelectContent>
              <SelectItem value="none" disabled={!!agent.tools.length}>
                Không dùng tài liệu
              </SelectItem>
              <SelectItem value="all">Toàn bộ kho</SelectItem>
              <SelectItem value="selected">Chỉ tài liệu được chọn</SelectItem>
            </SelectContent>
          </Select>
          {agent.rag === "selected" && (
            <div className="grid gap-2 max-h-24 overflow-auto p-1">
              {files.map((f) => (
                <Label key={f.id}>
                  <Checkbox
                    checked={agent.documentIds.includes(f.id)}
                    onCheckedChange={() => update({ documentIds: toggle(agent.documentIds, f.id) })}
                  />
                  {f.fileName}
                </Label>
              ))}
              {!files.length && (
                <p className="field-hint">Thêm tài liệu trong Kho quy trình trước khi chọn.</p>
              )}
            </div>
          )}
          <div className="flex flex-wrap gap-3">
            {tools.map(([id, label]) => (
              <Label key={id}>
                <Checkbox
                  checked={agent.tools.includes(id)}
                  onCheckedChange={() => update({ tools: toggle(agent.tools, id) })}
                  disabled={agent.rag === "none"}
                />
                {label}
              </Label>
            ))}
          </div>
          <p className="field-hint">
            Chọn nguồn quy trình để bật công cụ MCP. Xóa thật luôn cần bạn xác nhận.
          </p>
        </>
      ) : (
        <>
          <Select
            value={modelId || "inherit"}
            onValueChange={(v) => {
              const id = v === "inherit" ? null : v;
              if (agent) update({ modelId: id });
              else form.updateTeam({ ...team, routerModelId: id });
            }}
          >
            <SelectTrigger aria-label="Model xử lý" className="w-full">
              <SelectValue />
            </SelectTrigger>
            <SelectContent>
              <SelectItem value="inherit">Theo model trong chat</SelectItem>
              {models.map((id) => (
                <SelectItem key={id} value={id}>
                  {id.replace("|", " · ")}
                </SelectItem>
              ))}
            </SelectContent>
          </Select>
          {cloud && (
            <Label>
              <Checkbox
                checked={team.allowCloud}
                onCheckedChange={(v) => form.updateTeam({ ...team, allowCloud: v === true })}
              />
              Cho phép gửi yêu cầu tới model online đã chỉ định kể cả khi chat chọn Local.
            </Label>
          )}
          {agent && (
            <Input
              aria-label="Mô tả nhiệm vụ"
              placeholder="Mô tả nhiệm vụ để Router phân công"
              value={agent.description}
              onChange={(e) => update({ description: e.target.value })}
            />
          )}
          <Label htmlFor="team-prompt">
            {agent ? "Prompt bổ sung cho System prompt chung" : "Prompt phân loại của Router"}
          </Label>
          <Textarea
            id="team-prompt"
            value={agent ? agent.prompt : team.routerPrompt}
            onChange={(e) =>
              agent
                ? update({ prompt: e.target.value })
                : form.updateTeam({ ...team, routerPrompt: e.target.value })
            }
          />
          {!agent && (
            <p className="field-hint">
              Router đọc tên và mô tả của các Agent đang bật. Chọn từng Agent ở trên để sửa nhiệm vụ và
              quyền.
            </p>
          )}
        </>
      )}
    </fieldset>
  );
}
