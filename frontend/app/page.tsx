"use client";

import { useEffect, useState, type FormEvent } from "react";
import {
  ArrowDownUp, ArrowLeft, ArrowRight, Check, ChevronDown, ClipboardList, Database,
  History, Layers3, RotateCcw, Search, ShieldCheck, Trash2, X,
} from "lucide-react";

type Line = { id: number; itemName: string; quantity: number; unit: string };
type DeletedLine = Line & { restoredAt: string | null; restoredBy: string | null };
type Preview = { previewId: string; code: string; expiresAt: string; rows: Line[] };
type Batch = { id: string; code: string; request: string; deletedAt: string; deletedBy: string; rows: DeletedLine[] };
type HistoryPage = { page: number; hasMore: boolean; batches: Batch[] };
type Notice = { type: "error" | "success"; text: string };

const dateFormatter = new Intl.DateTimeFormat("vi-VN", {
  dateStyle: "short", timeStyle: "short", timeZone: "Asia/Bangkok",
});

async function api<T>(path: string, options?: RequestInit): Promise<T> {
  const response = await fetch(`/api${path}`, { cache: "no-store", ...options });
  if (!response.ok) {
    const problem = await response.json().catch(() => null);
    throw new Error(problem?.detail ?? "Không thể kết nối với dịch vụ. Hãy thử lại.");
  }
  return response.json();
}

function post<T>(path: string, body?: object) {
  return api<T>(path, {
    method: "POST",
    headers: { "X-Lnt-Action": "inventory", "Content-Type": "application/json" },
    body: body ? JSON.stringify(body) : undefined,
  });
}

function errorText(error: unknown) {
  return error instanceof Error ? error.message : "Thao tác chưa hoàn tất. Hãy thử lại.";
}

export default function Dashboard() {
  const [request, setRequest] = useState("");
  const [preview, setPreview] = useState<Preview | null>(null);
  const [history, setHistory] = useState<HistoryPage | null>(null);
  const [historyError, setHistoryError] = useState("");
  const [busy, setBusy] = useState<string | null>(null);
  const [notice, setNotice] = useState<Notice | null>(null);
  const [expanded, setExpanded] = useState<string | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    api<HistoryPage>("/history", { signal: controller.signal })
      .then(setHistory)
      .catch((error: unknown) => {
        if (!controller.signal.aborted) setHistoryError(errorText(error));
      });
    return () => controller.abort();
  }, []);

  async function loadHistory(page: number) {
    try {
      setHistory(await api<HistoryPage>(`/history?page=${page}`));
      setHistoryError("");
    } catch (error) {
      setHistoryError(errorText(error));
    }
  }

  async function goToPage(page: number) {
    setBusy("history");
    await loadHistory(page);
    setBusy(null);
  }

  function updateRequest(value: string) {
    setRequest(value);
    setPreview(null);
    setNotice(null);
  }

  async function showPreview(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setBusy("preview");
    setPreview(null);
    setNotice(null);
    try {
      setPreview(await post<Preview>("/previews", { request }));
    } catch (error) {
      setNotice({ type: "error", text: errorText(error) });
    } finally {
      setBusy(null);
    }
  }

  async function confirmDelete() {
    if (!preview) return;
    setBusy("delete");
    setNotice(null);
    try {
      const result = await post<{ batchId: string; deletedCount: number }>(`/previews/${preview.previewId}/confirm`);
      setPreview(null);
      setNotice({ type: "success", text: `Đã xóa ${result.deletedCount} dòng của phiếu ${preview.code}.` });
      setExpanded(result.batchId);
      await loadHistory(1);
    } catch (error) {
      setNotice({ type: "error", text: errorText(error) });
    } finally {
      setBusy(null);
    }
  }

  async function restore(batch: Batch, line?: DeletedLine) {
    const operation = line ? `${batch.id}/lines/${line.id}` : batch.id;
    setBusy(operation);
    setNotice(null);
    try {
      const result = await post<{ restoredCount: number }>(`/history/${operation}/restore`);
      setNotice({
        type: "success",
        text: result.restoredCount
          ? `Đã khôi phục ${result.restoredCount} dòng của phiếu ${batch.code}.`
          : "Các dòng đã được khôi phục.",
      });
      await loadHistory(history?.page ?? 1);
    } catch (error) {
      setNotice({ type: "error", text: errorText(error) });
    } finally {
      setBusy(null);
    }
  }

  return (
    <div className="app-shell">
      <aside className="sidebar">
        <a className="brand" href="#request">
          <span className="brand-icon"><Layers3 size={23} /></span>
          <span>LNT Agent<small>Công cụ nội bộ</small></span>
        </a>
        <nav aria-label="Điều hướng">
          <a href="#request"><Database size={17} /> Quản lý dữ liệu</a>
          <a href="#history"><History size={17} /> Lịch sử thao tác</a>
        </nav>
        <div className="environment"><span className="status-dot" /> SQL Server test</div>
      </aside>

      <main>
        <div className="content">
          <header className="page-header">
            <div>
              <h1>Quản lý dữ liệu kho</h1>
              <p>Xóa phiếu theo mã và khôi phục từ lịch sử thao tác.</p>
            </div>
            <span className="sample-tag"><ShieldCheck size={16} /> Dữ liệu mẫu</span>
          </header>

          {notice && (
            <div className={`notice ${notice.type}`} role={notice.type === "error" ? "alert" : "status"}>
              {notice.type === "success" ? <Check size={17} /> : <ShieldCheck size={17} />}
              <span>{notice.text}</span>
              <button type="button" className="icon-button" onClick={() => setNotice(null)} aria-label="Đóng thông báo"><X size={16} /></button>
            </div>
          )}

          <section id="request" className="card" aria-labelledby="request-heading">
            <div className="section-heading">
              <span className="section-icon"><Search size={20} /></span>
              <div><h2 id="request-heading">Yêu cầu xóa</h2><p>Nhập mã phiếu hoặc mô tả yêu cầu bằng tiếng Việt.</p></div>
            </div>
            <form onSubmit={showPreview}>
              <label htmlFor="request-input">Mã phiếu hoặc yêu cầu</label>
              <div className="form-row">
                <input id="request-input" value={request} onChange={(event) => updateRequest(event.target.value)}
                  placeholder="Ví dụ: Phiếu PN101 nhập nhầm, xóa giúp tôi" maxLength={200} required disabled={busy !== null} autoComplete="off" />
                <button className="primary" type="submit" disabled={!request.trim() || busy !== null}>
                  <Search size={17} /> {busy === "preview" ? "Đang xử lý…" : "Xem trước"}
                </button>
              </div>
            </form>
            <div className="suggestions">
              <span>Mã mẫu</span>
              {["PN101", "PN102", "PN103"].map((code) => (
                <button key={code} type="button" disabled={busy !== null} onClick={() => updateRequest(code)}>{code}</button>
              ))}
            </div>

            {preview && (
              <section className="preview" aria-label="Kết quả xem trước">
                <div className="preview-heading">
                  <div><strong>Phiếu {preview.code}</strong><p>Mã xác nhận hết hạn lúc {dateFormatter.format(new Date(preview.expiresAt))}.</p></div>
                  <span className="count-tag">{preview.rows.length} dòng</span>
                </div>
                <div className="table-scroll">
                  <table>
                    <thead><tr><th scope="col">Mã dòng</th><th scope="col">Vật tư</th><th scope="col">Số lượng</th><th scope="col">Đơn vị</th></tr></thead>
                    <tbody>{preview.rows.map((row) => (
                      <tr key={row.id}><td>#{row.id}</td><td>{row.itemName}</td><td>{row.quantity}</td><td>{row.unit}</td></tr>
                    ))}</tbody>
                  </table>
                </div>
                <div className="preview-actions">
                  <button type="button" className="secondary" disabled={busy !== null} onClick={() => setPreview(null)}>Hủy</button>
                  <button type="button" className="danger" disabled={busy !== null} onClick={confirmDelete}>
                    <Trash2 size={16} /> {busy === "delete" ? "Đang xóa…" : `Xác nhận xóa ${preview.rows.length} dòng`}
                  </button>
                </div>
              </section>
            )}
          </section>

          <section id="history" className="card" aria-labelledby="history-heading">
            <div className="section-heading history-heading">
              <span className="section-icon history-icon"><History size={20} /></span>
              <div><h2 id="history-heading">Lịch sử thao tác</h2><p>Xem các lượt xóa và khôi phục dòng cần dùng lại.</p></div>
              <button className="secondary reload" type="button" disabled={busy !== null}
                onClick={() => goToPage(history?.page ?? 1)}><RotateCcw size={15} /> Tải lại</button>
            </div>
            {historyError && <p className="history-error" role="alert">{historyError}</p>}
            {!history && !historyError && <p className="empty" role="status">Đang tải lịch sử…</p>}
            {history?.batches.length === 0 && (
              <div className="empty">
                <ClipboardList size={28} />
                <strong>Chưa có lượt xóa nào</strong>
                <span>Lượt xóa sẽ xuất hiện tại đây sau khi bạn xác nhận.</span>
              </div>
            )}
            {history?.batches.map((batch) => {
              const remaining = batch.rows.filter((row) => !row.restoredAt).length;
              const isExpanded = expanded === batch.id;
              return (
                <article key={batch.id} className="batch">
                  <button type="button" className="batch-summary" aria-expanded={isExpanded}
                    aria-controls={`batch-${batch.id}`} onClick={() => setExpanded(isExpanded ? null : batch.id)}>
                    <span className="batch-icon"><ArrowDownUp size={17} /></span>
                    <span className="batch-title"><strong>Phiếu {batch.code}</strong><small>{dateFormatter.format(new Date(batch.deletedAt))} · {batch.deletedBy}</small></span>
                    <span className={remaining === 0 ? "restore-tag done" : "restore-tag"}>
                      {remaining === 0 ? "Đã khôi phục" : `Còn ${remaining}/${batch.rows.length} dòng đã xóa`}
                    </span>
                    <ChevronDown size={17} className={isExpanded ? "chevron open" : "chevron"} />
                  </button>
                  {isExpanded && (
                    <div className="batch-details" id={`batch-${batch.id}`}>
                      <div className="batch-actions">
                        <span title={batch.request}>Yêu cầu: {batch.request}</span>
                        {remaining > 0 && (
                          <button className="secondary" type="button" disabled={busy !== null} onClick={() => restore(batch)}>
                            <RotateCcw size={15} /> {busy === batch.id ? "Đang khôi phục…" : "Khôi phục cả lượt"}
                          </button>
                        )}
                      </div>
                      <div className="table-scroll">
                        <table>
                          <thead><tr><th scope="col">Mã dòng</th><th scope="col">Vật tư</th><th scope="col">Số lượng</th><th scope="col">Khôi phục</th></tr></thead>
                          <tbody>{batch.rows.map((row) => (
                            <tr key={row.id}>
                              <td>#{row.id}</td><td>{row.itemName}</td><td>{row.quantity} {row.unit}</td>
                              <td>{row.restoredAt ? (
                                <span className="restored-meta">{dateFormatter.format(new Date(row.restoredAt))} · {row.restoredBy}</span>
                              ) : (
                                <button className="text-button" type="button" aria-label={`Khôi phục dòng ${row.id}`}
                                  disabled={busy !== null} onClick={() => restore(batch, row)}>
                                  {busy === `${batch.id}/lines/${row.id}` ? "Đang khôi phục…" : "Khôi phục dòng"}
                                </button>
                              )}</td>
                            </tr>
                          ))}</tbody>
                        </table>
                      </div>
                    </div>
                  )}
                </article>
              );
            })}
            {history && (history.page > 1 || history.hasMore) && (
              <div className="pagination">
                <button className="secondary" type="button" disabled={busy !== null || history.page <= 1} onClick={() => goToPage(history.page - 1)}><ArrowLeft size={15} /> Trước</button>
                <span>Trang {history.page}</span>
                <button className="secondary" type="button" disabled={busy !== null || !history.hasMore} onClick={() => goToPage(history.page + 1)}>Sau <ArrowRight size={15} /></button>
              </div>
            )}
          </section>
        </div>
      </main>
    </div>
  );
}
