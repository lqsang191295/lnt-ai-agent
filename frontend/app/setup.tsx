"use client";

import { useState, type ChangeEvent } from "react";
import { ArrowLeft, ArrowRight, Bot, Check, Database, FileText, Layers3, Settings2, ShieldCheck, Trash2, Upload } from "lucide-react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Card } from "@/components/ui/card";
import { Checkbox } from "@/components/ui/checkbox";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Progress } from "@/components/ui/progress";
import { RadioGroup, RadioGroupItem } from "@/components/ui/radio-group";
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select";
import { Textarea } from "@/components/ui/textarea";
import { errorText, post } from "./api-client";

type Provider = "local" | "openai" | "gemini" | "anthropic";
type Knowledge = { name: string; text: string };

export type Setup = {
  ready: boolean;
  provider: Provider;
  model: string;
  maxTokens: number;
  localUrl: string;
  cloudConsent: boolean;
  prompt: string;
  documents: Knowledge[];
  revision: string | null;
  hasApiKey: boolean;
  models: { id: string; provider: Provider; model: string }[];
  sqlSource: string;
  sqlSources: { id: string; server: string; database: string }[];
};

const providers = [
  { id: "local", name: "Local", detail: "llama.cpp, Ollama", model: "lnt-qwen" },
  { id: "openai", name: "OpenAI", detail: "API GPT", model: "gpt-4.1-mini" },
  { id: "gemini", name: "Google Gemini", detail: "Gemini API", model: "gemini-2.5-flash" },
  { id: "anthropic", name: "Anthropic", detail: "API Claude", model: "claude-haiku-4-5" },
] as const;

const steps = [
  { title: "Mô hình", detail: "Chọn dịch vụ xử lý yêu cầu", icon: Bot },
  { title: "System prompt", detail: "Đặt vai trò và quy ước nghiệp vụ", icon: Settings2 },
  { title: "Ghi chú nghiệp vụ", detail: "Bổ sung ngữ cảnh ngắn cho agent", icon: FileText },
  { title: "SQL Server · MCP", detail: "Kiểm tra công cụ đọc dữ liệu", icon: Database },
  { title: "Kiểm tra và lưu", detail: "Xác nhận quy trình vận hành", icon: ShieldCheck },
];

export function AgentSetup({ initial, onSaved, onCancel }: {
  initial: Setup; onSaved: (saved: Setup) => void; onCancel?: () => void;
}) {
  const [draft, setDraft] = useState(() => ({
    ...initial,
    maxTokens: initial.maxTokens ?? 1024,
    sqlSource: initial.sqlSources.some((source) => source.id === initial.sqlSource) ? initial.sqlSource : "default",
  }));
  const [step, setStep] = useState(0);
  const [furthest, setFurthest] = useState(initial.ready ? steps.length - 1 : 0);
  const [key, setKey] = useState("");
  const [review, setReview] = useState(false);
  const [busy, setBusy] = useState(false);
  const [note, setNote] = useState("");
  const [noteName, setNoteName] = useState("");
  const documentsSize = draft.documents.reduce((sum, doc) => sum + doc.text.length, 0);
  const current = steps[step];
  const provider = providers.find((item) => item.id === draft.provider)!;
  const sql = draft.sqlSources.find((item) => item.id === draft.sqlSource)!;
  const canUseSavedKey = draft.provider !== "local" && initial.ready &&
    initial.models.some((saved) => saved.provider === draft.provider);

  function changeModel(fields: Partial<Setup>) {
    setDraft((old) => ({ ...old, ...fields }));
    setFurthest(0);
    setReview(false);
  }

  function changeStep(next: number) {
    setStep(next);
  }

  function addDocuments(notes: Knowledge[]) {
    if (draft.documents.length + notes.length > 5 || notes.some((doc) => !doc.text.trim()) ||
        documentsSize + notes.reduce((sum, doc) => sum + doc.text.length, 0) > 3000) {
      toast.error("Thêm tối đa 5 ghi chú có nội dung, tổng cộng không quá 3.000 ký tự.");
      return false;
    }
    setDraft((old) => ({ ...old, documents: [...old.documents, ...notes] }));
    setReview(false);
    toast.success("Đã thêm ghi chú vào bản nháp.");
    return true;
  }

  async function upload(event: ChangeEvent<HTMLInputElement>) {
    const files = Array.from(event.target.files ?? []);
    event.target.value = "";
    if (files.length === 0) return;
    if (files.some((file) => !/\.(txt|md)$/i.test(file.name) || file.size > 12000)) {
      toast.error("Chọn tệp .txt hoặc .md có kích thước tối đa 12 KB.");
      return;
    }
    try {
      const notes = await Promise.all(files.map(async (file) => ({
        name: file.name.slice(0, 120), text: (await file.text()).trim(),
      })));
      addDocuments(notes);
    } catch (error) {
      toast.error(errorText(error));
    }
  }

  async function advance(save = false) {
    if (save && (note.trim() || noteName.trim())) {
      changeStep(2);
      toast.error("Hãy thêm ghi chú đang soạn vào danh sách hoặc xóa nội dung nháp trước khi lưu.");
      return;
    }
    if (save && !draft.prompt.trim()) {
      changeStep(1);
      toast.error("System prompt không được để trống.");
      return;
    }
    setBusy(true);
    const data = { ...draft, apiKey: key, reviewConfirmed: initial.ready || review };
    try {
      const modelChanged = draft.provider !== initial.provider || draft.model !== initial.model ||
        draft.localUrl !== initial.localUrl || !!key.trim();
      const checkModel = save ? !initial.ready || modelChanged : step === 0;
      const checkSql = save ? !initial.ready || draft.sqlSource !== initial.sqlSource : step === 3;
      await Promise.all([
        checkModel && post("/setup/model-check", data),
        checkSql && post("/setup/sql-check", { sqlSource: draft.sqlSource }),
      ]);
      if (save) {
        onSaved(await post<Setup>("/setup", data));
        toast.success("Đã lưu cấu hình agent.");
        return;
      }
      if (checkModel) toast.success("Đã kết nối với model.");
      if (checkSql) toast.success("Đã kết nối với SQL Server.");
      setFurthest(Math.max(furthest, step + 1));
      changeStep(step + 1);
    } catch (error) {
      const message = errorText(error);
      toast.error(save ? "Không thể lưu cấu hình" : "Kiểm tra kết nối thất bại", {
        description: message === "Kiểm tra prompt, tài liệu và xác nhận quy trình trước khi lưu." && draft.prompt.length > 1500
          ? "Backend đang dùng giới hạn cũ. Hãy khởi động lại backend trong Visual Studio rồi bấm Lưu lại."
          : message,
        duration: 8000,
      });
    } finally {
      setBusy(false);
    }
  }

  const modelValid = Number.isInteger(draft.maxTokens) && draft.maxTokens >= 64 && draft.maxTokens <= 2048 &&
    !!draft.model.trim() && (draft.provider === "local" ? !!draft.localUrl.trim() : draft.cloudConsent && (!!key.trim() || canUseSavedKey));
  const canAdvance = step === 0 ? modelValid
    : step === 1 ? !!draft.prompt.trim() : step === 2 ? !note.trim() : step !== 4 || initial.ready || review;

  return (
    <div className="app-shell setup-shell">
      <aside className="sidebar">
        <div className="brand"><span className="brand-icon"><Layers3 size={23} /></span><span>LNT Agent<small>Công cụ nội bộ</small></span></div>
        <nav aria-label="Các bước cấu hình" className="step-nav">
          {steps.map(({ title, detail, icon: Icon }, index) => (
            <Button variant="ghost" key={title} type="button" aria-label={title} title={title} disabled={busy || index > furthest}
              aria-current={index === step ? "step" : undefined} onClick={() => changeStep(index)}>
              <span className="step-indicator">{index < furthest && index !== step
                ? <><Check className="max-[651px]:hidden" size={16} /><Icon className="min-[651px]:hidden" size={16} /></>
                : <Icon size={16} />}</span>
              <span>{title}<small>{detail}</small></span>
            </Button>
          ))}
        </nav>
        <div className="environment"><span className="status-dot" /> SQL Server test</div>
      </aside>
      <main>
        <div className="content setup-content">
          <header className="page-header">
            <div><h1>{initial.ready ? "Cấu hình agent" : "Thiết lập agent"}</h1><p>Kiểm tra mô hình và nguồn dữ liệu trước khi vận hành.</p></div>
            {onCancel && <div className="flex shrink-0 items-center gap-2">
              <Button type="button" variant="outline" disabled={busy} onClick={onCancel}>Hủy chỉnh sửa</Button>
              <Button type="button" disabled={busy || !modelValid} onClick={() => advance(true)}>Lưu</Button>
            </div>}
          </header>
          <div className="setup-progress">
            <span>Bước {step + 1} / {steps.length}</span>
            <Progress className="flex-1" value={(step + 1) / steps.length * 100} aria-label="Tiến độ thiết lập" />
          </div>
          <Card className="setup-card" role="region" aria-labelledby="setup-step">
            <div className="section-heading">
              <span className="section-icon"><current.icon size={21} /></span>
              <div><h2 id="setup-step">{current.title}</h2><p>{current.detail}</p></div>
            </div>
            {step === 0 && (
              <div className="setup-fields model-fields">
                <fieldset>
                  <legend>Nhà cung cấp mô hình</legend>
                  <RadioGroup className="provider-picker" value={draft.provider} disabled={busy} onValueChange={(id: Provider) => {
                    const item = providers.find((provider) => provider.id === id)!;
                    const previous = initial.models.find((saved) => saved.provider === id);
                    setKey("");
                    changeModel({ provider: id, model: previous?.model ?? item.model, cloudConsent: false });
                  }}>
                  {providers.map((item) => (
                    <Label htmlFor={`setup-provider-${item.id}`} className={draft.provider === item.id ? "provider selected" : "provider"} key={item.id}>
                      <RadioGroupItem id={`setup-provider-${item.id}`} value={item.id} />
                      <span><strong>{item.name}</strong><small>{item.detail}</small></span>
                    </Label>
                  ))}
                  </RadioGroup>
                </fieldset>
                <label className="model-name">Model mặc định<Input value={draft.model} onChange={(event) => changeModel({ model: event.target.value })} disabled={busy} maxLength={150} /></label>
                <label className="model-limit">Max Tokens<Input type="number" min={64} max={2048} value={draft.maxTokens || ""}
                  onChange={(event) => changeModel({ maxTokens: Number(event.target.value) })} disabled={busy} /></label>
                <p className="field-hint">Bạn có thể đổi model trong chat và đặt giới hạn từ 64 đến 2.048 token mỗi lượt.</p>
                {draft.provider === "local" ? (
                  <label>Địa chỉ model cục bộ<Input value={draft.localUrl} onChange={(event) => changeModel({ localUrl: event.target.value })} disabled={busy} placeholder="http://127.0.0.1:8091/" /></label>
                ) : (
                  <>
                    <label>API key <Input type="password" value={key} autoComplete="off" maxLength={500}
                      placeholder={canUseSavedKey ? "Đã lưu · chỉ nhập nếu muốn đổi" : "Nhập API key của nhà cung cấp"}
                      onChange={(event) => { setKey(event.target.value); setFurthest(0); setReview(false); }} disabled={busy} /></label>
                    <Label htmlFor="cloud-consent" className="check-label"><Checkbox id="cloud-consent" checked={draft.cloudConsent} disabled={busy}
                      onCheckedChange={(checked) => changeModel({ cloudConsent: checked === true })} />
                      <span>Tôi cho phép gửi câu yêu cầu, prompt và tài liệu mẫu tới {provider.name}. Tôi sẽ chỉ dùng dữ liệu mẫu.</span>
                    </Label>
                  </>
                )}
              </div>
            )}
            {step === 1 && (
              <div className="setup-fields prompt-fields">
                <Textarea aria-label="System prompt" value={draft.prompt} disabled={busy}
                  onChange={(event) => { setDraft({ ...draft, prompt: event.target.value }); setReview(false); }} />
                <p className="field-hint">{draft.prompt.length.toLocaleString("vi-VN")} ký tự · Prompt và hội thoại cần vừa với cửa sổ ngữ cảnh của model.</p>
              </div>
            )}
            {step === 2 && (
              <div className="setup-fields note-fields">
                <p className="field-hint">Thêm ghi chú ngắn tại đây. Tải tài liệu đầy đủ trong Kho quy trình.</p>
                <label className="upload-zone"><Upload size={20} /><span>Chọn tệp .txt hoặc .md</span>
                  <Input type="file" aria-label="Tải tài liệu" accept=".txt,.md" multiple onChange={upload} />
                </label>
                {draft.documents.length > 0 && <ul className="document-list">{draft.documents.map((document, index) => (
                  <li key={index}><FileText size={17} /><span>{document.name}<small>{document.text.length} ký tự</small></span>
                    <Button type="button" variant="ghost" size="icon" className="ml-auto" aria-label={`Bỏ ${document.name}`} onClick={() => {
                      setDraft({ ...draft, documents: draft.documents.filter((_, item) => item !== index) });
                      setReview(false);
                    }}><Trash2 size={16} /></Button>
                  </li>
                ))}</ul>}
                <label className="note-name">Tên ghi chú<Input value={noteName} maxLength={120} onChange={(event) => setNoteName(event.target.value)} /></label>
                <label className="note-text">Nội dung ghi chú<Textarea rows={4} value={note} maxLength={3000} onChange={(event) => setNote(event.target.value)} /></label>
                <div className="note-controls"><Button type="button" variant="outline" disabled={!note.trim()} onClick={() => {
                  if (addDocuments([{ name: noteName.trim() || "Ghi chú nghiệp vụ", text: note.trim() }])) {
                    setNote(""); setNoteName("");
                  }
                }}>Thêm ghi chú</Button><span className="field-hint">{documentsSize.toLocaleString("vi-VN")} / 3.000 ký tự</span></div>
              </div>
            )}
            {step === 3 && (
              <div className="setup-fields">
                <div className="grid gap-2"><Label htmlFor="setup-sql-source">Nguồn SQL Server test</Label><Select value={draft.sqlSource} disabled={busy} onValueChange={(sqlSource) => {
                  setDraft({ ...draft, sqlSource });
                  setFurthest(Math.min(furthest, 3));
                  setReview(false);
                }}>
                  <SelectTrigger id="setup-sql-source" className="w-full"><SelectValue /></SelectTrigger>
                  <SelectContent>{draft.sqlSources.map((item) => <SelectItem key={item.id} value={item.id}>{item.id === "default" ? "Nguồn mặc định" : item.id} · {item.server}</SelectItem>)}</SelectContent>
                </Select></div>
                <dl className="setup-summary">
                  <div><dt>Cơ sở dữ liệu test</dt><dd>{sql.database}</dd></div>
                  <div><dt>Công cụ MCP tích hợp</dt><dd>Kiểm tra kết nối · Xem trước theo mã hoặc điều kiện</dd></div>
                </dl>
                <p className="field-hint">Chọn nguồn test đã khai báo ở backend. MCP đọc phiếu, còn ứng dụng xử lý xác nhận xóa và khôi phục.</p>
              </div>
            )}
            {step === 4 && (
              <div className="setup-fields">
                <dl className="setup-summary">
                  <div><dt>Mô hình</dt><dd>{provider.name} · {draft.model}</dd></div>
                  <div><dt>Tài liệu</dt><dd>{draft.documents.length ? `${draft.documents.length} tài liệu` : "Chưa thêm tài liệu"}</dd></div>
                  <div><dt>Nguồn dữ liệu</dt><dd>{sql.server} · {sql.database} · MCP</dd></div>
                </dl>
                {!initial.ready && <Label className="check-label" htmlFor="setup-review"><Checkbox id="setup-review" checked={review} disabled={busy} onCheckedChange={(checked) => setReview(checked === true)} />
                  <span>Tôi đã kiểm tra cấu hình. Mỗi lượt xóa cần xem trước và xác nhận, có lịch sử để khôi phục.</span></Label>}
              </div>
            )}
            <div className="setup-actions">
              <Button variant="outline" type="button" disabled={step === 0 || busy} onClick={() => changeStep(step - 1)}><ArrowLeft size={16} /> Quay lại</Button>
              <Button type="button" disabled={!canAdvance || busy} onClick={() => advance(step === 4)}>
                {busy ? "Đang kiểm tra…" : step === 0 || step === 3 ? "Kiểm tra và tiếp tục" : step === 4 ? "Lưu và vào app" : "Tiếp tục"}
                {!busy && <ArrowRight size={16} />}
              </Button>
            </div>
          </Card>
        </div>
      </main>
    </div>
  );
}
