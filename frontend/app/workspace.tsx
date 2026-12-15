"use client";

import {
  useEffect,
  useRef,
  useState,
  type FormEvent,
  type ReactNode,
} from "react";
import {
  Activity,
  ArrowDownLeft,
  ArrowUp,
  BookOpen,
  ChevronDown,
  Database,
  History,
  LoaderCircle,
  RotateCcw,
  Settings2,
  Trash2,
  X,
} from "lucide-react";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { toast } from "sonner";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import {
  Accordion,
  AccordionContent,
  AccordionItem,
  AccordionTrigger,
} from "@/components/ui/accordion";
import {
  Drawer,
  DrawerClose,
  DrawerContent,
  DrawerDescription,
  DrawerHeader,
  DrawerTitle,
  DrawerTrigger,
} from "@/components/ui/drawer";
import { ScrollArea } from "@/components/ui/scroll-area";
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from "@/components/ui/table";
import { Textarea } from "@/components/ui/textarea";
import { api, errorText, post, streamChat } from "./api-client";
import { ModelPicker, type ModelChoice, modelProviders } from "./model-picker";
import { KnowledgePanel } from "./knowledge-panel";
import type { Setup } from "./setup";

type Line = {
  id: number;
  itemName: string | null;
  quantity: number | null;
  unit: string | null;
  soPhieu: string | null;
  gioiTinh: string | null;
  ngay: string | null;
};
type DeletedLine = Line & {
  restoredAt: string | null;
  restoredBy: string | null;
};
type Preview = {
  previewId: string;
  code: string | null;
  table: string;
  filter: string;
  expiresAt: string;
  rows: Line[];
};
type Batch = {
  id: string;
  code: string;
  table: string;
  filter: string | null;
  request: string;
  deletedAt: string;
  deletedBy: string;
  rows: DeletedLine[];
};
type HistoryPage = { page: number; hasMore: boolean; batches: Batch[] };
type ActivityEntry = {
  at: string;
  text: string;
  status: "running" | "waiting" | "done" | "error";
};
type ReadResult = {
  table: string;
  columns: string[];
  rows: (string | null)[][];
  filters: string[];
  page: number;
  hasMore: boolean;
  totalCount?: string | null;
};
type KnowledgeSource = {
  fileName: string;
  location: string;
  excerpt: string;
  url: string;
};
type ChatRead = {
  kind: "read";
  id: string;
  result: ReadResult;
  sources?: KnowledgeSource[];
};
type ChatPreview = {
  kind: "preview";
  preview: Preview;
  sources?: KnowledgeSource[];
};
type KnowledgeReply = {
  kind: "knowledge";
  answer: string;
  sources: KnowledgeSource[];
};

function PolicySources({ sources = [] }: { sources?: KnowledgeSource[] }) {
  if (!sources.length) return null;
  return (
    <Accordion type="multiple" aria-label="Nguồn quy trình">
      {sources.map((source, index) => (
        <AccordionItem key={index} value={String(index)}>
          <AccordionTrigger className="text-left">
            <span className="min-w-0 wrap-break-word">
              {source.fileName} · {source.location}
            </span>
          </AccordionTrigger>
          <AccordionContent>
            <p className="mb-2 text-muted-foreground">{source.excerpt}</p>
            <a className="font-medium text-primary underline" href={source.url}>
              Tải tài liệu gốc
            </a>
          </AccordionContent>
        </AccordionItem>
      ))}
    </Accordion>
  );
}
type Reply =
  | { kind: "chat"; answer: string; continuationId?: string | null }
  | ChatRead
  | ChatPreview
  | KnowledgeReply
  | { kind: "error" | "notice"; text: string };
type Turn = {
  id: string;
  request: string;
  model: ModelChoice;
  reply?: Reply;
  error?: string;
};

const dates = new Intl.DateTimeFormat("vi-VN", {
  dateStyle: "short",
  timeStyle: "short",
  timeZone: "Asia/Bangkok",
});
const suggestions = [
  {
    title: "Tra cứu phiếu BHYT",
    text: "Lấy các phiếu trong BV_PhieuThuBHYT có giới tính nữ từ ngày 14/12/2026 đến ngày 15/12/2026",
  },
  {
    title: "Tìm vật tư trong kho",
    text: "Lấy dữ liệu bảng InventoryLine có số lượng ít nhất 20",
  },
  {
    title: "Xem trước một lượt xóa",
    text: "Xóa phiếu trong bảng BV_PhieuThuBHYT nếu GioiTinh = N'Nữ' và Ngay >= '14/12/2026' và Ngay <= '15/12/2026'",
  },
];
const activityLabel = {
  running: "Bắt đầu",
  waiting: "Chờ xác nhận",
  done: "Hoàn tất",
  error: "Lỗi",
} as const;

function receiptDate(value: string | null) {
  if (!value) return "";
  return value.replace("T", " ");
}

function targetName(entry: { code: string | null; table: string }) {
  return entry.code ? `phiếu ${entry.code}` : `bảng ${entry.table}`;
}

function DataTable({
  columns,
  rows,
}: {
  columns: string[];
  rows: ReactNode[][];
}) {
  return (
    <Table>
      <TableHeader className="bg-muted/50">
        <TableRow>
          {columns.map((column) => (
            <TableHead key={column} scope="col">
              {column}
            </TableHead>
          ))}
        </TableRow>
      </TableHeader>
      <TableBody>
        {rows.map((row, index) => (
          <TableRow key={index}>
            {row.map((cell, i) => (
              <TableCell key={i}>{cell ?? "NULL"}</TableCell>
            ))}
          </TableRow>
        ))}
      </TableBody>
    </Table>
  );
}

function lineCells(line: Line, inventory: boolean): ReactNode[] {
  return inventory
    ? [line.id, line.itemName, line.quantity, line.unit]
    : [line.id, line.soPhieu, line.gioiTinh, receiptDate(line.ngay)];
}

const lineHeaders = (inventory: boolean) =>
  inventory
    ? ["ID", "Vật tư", "Số lượng", "Đơn vị"]
    : ["ID", "Số phiếu", "Giới tính", "Ngày"];

function Panel({
  title,
  description,
  icon,
  open,
  onOpenChange,
  children,
}: {
  title: string;
  description: string;
  icon: ReactNode;
  open: boolean;
  onOpenChange: (open: boolean) => void;
  children: ReactNode;
}) {
  return (
    <Drawer direction="right" open={open} onOpenChange={onOpenChange}>
      <DrawerTrigger asChild>
        <Button
          variant="ghost"
          className="gap-2 px-2.5 sm:px-3"
          aria-label={title}
          title={title}
        >
          {icon}
          <span className="hidden sm:inline">{title}</span>
        </Button>
      </DrawerTrigger>
      <DrawerContent className="data-[vaul-drawer-direction=right]:w-[min(100%,44rem)] data-[vaul-drawer-direction=right]:sm:max-w-none">
        <DrawerHeader className="border-b px-5 py-4 pr-14">
          <DrawerTitle>{title}</DrawerTitle>
          <DrawerDescription>{description}</DrawerDescription>
        </DrawerHeader>
        <DrawerClose asChild>
          <Button
            className="absolute top-3 right-3"
            size="icon"
            variant="ghost"
            aria-label={`Đóng ${title}`}
          >
            <X />
          </Button>
        </DrawerClose>
        <div
          className="min-h-0 flex-1 overflow-y-auto overscroll-contain p-4 sm:p-5"
          data-vaul-no-drag
        >
          {children}
        </div>
      </DrawerContent>
    </Drawer>
  );
}

export function Workspace({
  setup,
  onEdit,
}: {
  setup: Setup;
  onEdit: () => void;
}) {
  const [value, setValue] = useState("");
  const [chosen, setChosen] = useState<{
    model: ModelChoice;
    revision: string | null;
  }>();
  const [knowledge, setKnowledge] = useState(false);
  const model =
    chosen?.revision === setup.revision && chosen
      ? chosen.model
      : setup.models[0];
  const [turns, setTurns] = useState<Turn[]>([]);
  const [busy, setBusy] = useState<string | null>(null);
  const [activityOpen, setActivityOpen] = useState(false);
  const [historyOpen, setHistoryOpen] = useState(false);
  const [activity, setActivity] = useState<ActivityEntry[]>([]);
  const [activityError, setActivityError] = useState("");
  const [history, setHistory] = useState<HistoryPage | null>(null);
  const [historyError, setHistoryError] = useState("");
  const viewport = useRef<HTMLDivElement>(null);
  const latestTurn = useRef<HTMLElement>(null);
  const composer = useRef<HTMLTextAreaElement>(null);
  const activeChat = useRef<AbortController | null>(null);
  useEffect(() => () => activeChat.current?.abort(), []);

  useEffect(() => {
    const scroller = viewport.current?.querySelector<HTMLElement>(
      "[data-slot=scroll-area-viewport]",
    );
    if (scroller && latestTurn.current) {
      const top =
        latestTurn.current.getBoundingClientRect().top -
        scroller.getBoundingClientRect().top;
      scroller.scrollTop += top - 16;
    }
  }, [turns.length]);

  useEffect(() => {
    if (!activityOpen) return;
    const controller = new AbortController();
    let pending = false;
    async function poll() {
      if (pending) return;
      pending = true;
      try {
        setActivity(
          await api<ActivityEntry[]>("/activity", {
            signal: controller.signal,
          }),
        );
        setActivityError("");
      } catch (error) {
        if (!controller.signal.aborted) setActivityError(errorText(error));
      } finally {
        pending = false;
      }
    }
    void poll();
    const timer = setInterval(poll, 1500);
    return () => {
      controller.abort();
      clearInterval(timer);
    };
  }, [activityOpen]);

  async function loadHistory(page: number) {
    try {
      setHistory(await api<HistoryPage>(`/history?page=${page}`));
      setHistoryError("");
    } catch (error) {
      setHistoryError(errorText(error));
    }
  }

  function patchTurn(id: string, patch: Partial<Turn>) {
    setTurns((prior) =>
      prior.map((turn) => (turn.id === id ? { ...turn, ...patch } : turn)),
    );
  }

  async function send(event?: FormEvent) {
    event?.preventDefault();
    const request = value.trim();
    if (!request || busy) return;
    const id = crypto.randomUUID();
    const turn = { id, request, model };
    setTurns((prior) => [...prior, turn]);
    setValue("");
    await respond(turn, knowledge);
  }

  async function respond(turn: Turn, useKnowledge: boolean) {
    if (busy || activeChat.current) return;
    const { id, request, model } = turn;
    const previous = turn.reply?.kind === "chat" ? turn.reply : undefined;
    const prefix = previous?.answer ?? "";
    const controller = new AbortController();
    activeChat.current = controller;
    setBusy(id);
    patchTurn(id, { error: "" });
    let partial = "";
    const scroller = viewport.current?.querySelector<HTMLElement>("[data-slot=scroll-area-viewport]");
    try {
      const reply = await streamChat<Reply>(
        { request, modelId: model.id, knowledge: useKnowledge, continuationId: previous?.continuationId },
        (text) => {
          partial = text;
          const follow = scroller && scroller.scrollHeight - scroller.scrollTop - scroller.clientHeight < 80;
          patchTurn(id, { reply: { kind: "chat", answer: prefix + text } });
          if (follow) requestAnimationFrame(() => { scroller.scrollTop = scroller.scrollHeight; });
        },
        controller.signal,
      );
      patchTurn(id, { reply: reply.kind === "chat" ? { ...reply, answer: prefix + reply.answer } : reply });
    } catch (error) {
      if (partial || previous) patchTurn(id, { error: errorText(error) });
      else patchTurn(id, { reply: { kind: "error", text: errorText(error) } });
    } finally {
      activeChat.current = null;
      setBusy(null);
    }
  }

  async function paginate(turn: Turn, reply: ChatRead, page: number) {
    setBusy(turn.id);
    patchTurn(turn.id, { error: "" });
    try {
      const result = await api<ReadResult>(`/chat/${reply.id}?page=${page}`);
      patchTurn(turn.id, { reply: { ...reply, result } });
    } catch (error) {
      patchTurn(turn.id, { error: errorText(error) });
    } finally {
      setBusy(null);
    }
  }

  async function finishPreview(turn: Turn, preview: Preview, confirm: boolean) {
    setBusy(turn.id);
    patchTurn(turn.id, { error: "" });
    try {
      if (confirm) {
        const result = await post<{ deletedCount: number }>(
          `/previews/${preview.previewId}/confirm`,
        );
        patchTurn(turn.id, {
          reply: {
            kind: "notice",
            text: `Đã xóa ${result.deletedCount} dòng của ${targetName(preview)}. Bạn có thể khôi phục trong Lịch sử thao tác.`,
          },
        });
        toast.success(`Đã xóa ${result.deletedCount} dòng.`);
        if (historyOpen) await loadHistory(1);
      } else {
        await post(`/previews/${preview.previewId}/cancel`);
        toast.info("Đã hủy bản xem trước.");
        patchTurn(turn.id, {
          reply: { kind: "notice", text: "Đã hủy bản xem trước." },
        });
      }
    } catch (error) {
      patchTurn(turn.id, { error: errorText(error) });
    } finally {
      setBusy(null);
    }
  }

  async function restore(batch: Batch, line?: DeletedLine) {
    setBusy("history");
    try {
      const path = `/history/${batch.id}${line ? `/lines/${line.id}` : ""}/restore`;
      const result = await post<{ restoredCount: number }>(path);
      toast.success(`Đã khôi phục ${result.restoredCount} dòng.`);
      await loadHistory(history?.page ?? 1);
    } catch (error) {
      toast.error(errorText(error));
    } finally {
      setBusy(null);
    }
  }

  function suggest(text: string) {
    setValue(text);
    composer.current?.focus();
  }

  return (
    <main id="request" className="chat-shell">
      <header className="chat-top">
        <div className="flex min-w-0 items-center gap-2.5">
          <span className="chat-mark">
            <Database size={17} />
          </span>
          <div className="min-w-0">
            <div className="truncate text-sm font-semibold sm:text-base">
              LNT Agent
            </div>
            <div className="hidden text-xs text-muted-foreground sm:block">
              SQL Server test
            </div>
          </div>
          <KnowledgePanel />
        </div>
        <div className="flex items-center gap-1">
          <Panel
            title="Hoạt động agent"
            description="Các bước xử lý trong phiên đang chạy."
            icon={<Activity />}
            open={activityOpen}
            onOpenChange={setActivityOpen}
          >
            {activityError && (
              <Alert variant="destructive">
                <AlertDescription>{activityError}</AlertDescription>
              </Alert>
            )}
            {!activityError && !activity.length && (
              <p className="p-2 text-muted-foreground">Chưa có hoạt động.</p>
            )}
            <ol className="grid gap-3">
              {activity.map((entry, index) => (
                <li key={`${entry.at}-${index}`}>
                  <Card size="sm">
                    <CardContent className="grid gap-1.5">
                      <div className="flex flex-wrap items-center justify-between gap-2">
                        <Badge
                          variant={
                            entry.status === "error"
                              ? "destructive"
                              : "secondary"
                          }
                        >
                          {activityLabel[entry.status]}
                        </Badge>
                        <time
                          className="text-xs text-muted-foreground"
                          dateTime={entry.at}
                        >
                          {dates.format(new Date(entry.at))}
                        </time>
                      </div>
                      <p>{entry.text}</p>
                    </CardContent>
                  </Card>
                </li>
              ))}
            </ol>
          </Panel>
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
                const remaining = batch.rows.filter(
                  (line) => !line.restoredAt,
                ).length;
                return (
                  <AccordionItem key={batch.id} value={batch.id}>
                    <AccordionTrigger className="text-left">
                      <span className="grid gap-1">
                        <span>
                          {batch.code ? `Phiếu ${batch.code}` : batch.table}
                        </span>
                        <span className="text-xs font-normal text-muted-foreground">
                          {dates.format(new Date(batch.deletedAt))} ·{" "}
                          {batch.deletedBy}
                        </span>
                      </span>
                      <Badge variant="secondary">
                        {remaining ? `Còn ${remaining} dòng` : "Đã khôi phục"}
                      </Badge>
                    </AccordionTrigger>
                    <AccordionContent className="min-w-0">
                      <p className="mb-2 wrap-break-word text-muted-foreground">
                        {batch.request}
                      </p>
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
                        columns={[
                          ...lineHeaders(Boolean(batch.code)),
                          "Khôi phục",
                        ]}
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
          <Button
            size="icon"
            variant="ghost"
            title="Cấu hình agent"
            aria-label="Cấu hình agent"
            onClick={onEdit}
            disabled={Boolean(busy)}
          >
            <Settings2 />
          </Button>
        </div>
      </header>

      <div className="min-h-0 min-w-0 overflow-hidden" ref={viewport}>
        <ScrollArea className="h-full min-w-0">
          {turns.length === 0 ? (
            <section className="chat-welcome">
              <span className="chat-welcome-mark">
                <Database size={27} strokeWidth={1.75} />
              </span>
              <h1>Bạn muốn xem dữ liệu nào?</h1>
              <p>Hỏi quy trình bệnh viện hoặc tra cứu SQL Server test.</p>
              <div className="mt-5 flex flex-wrap justify-center gap-2">
                <Button
                  variant="outline"
                  size="sm"
                  onClick={() => {
                    setKnowledge(true);
                    suggest("Quy trình bàn giao ca có những bước nào?");
                  }}
                >
                  Hỏi quy trình bệnh viện
                  <ArrowDownLeft />
                </Button>
                {suggestions.map((sample) => (
                  <Button
                    key={sample.title}
                    variant="outline"
                    size="sm"
                    onClick={() => {
                      setKnowledge(false);
                      suggest(sample.text);
                    }}
                  >
                    {sample.title}
                    <ArrowDownLeft />
                  </Button>
                ))}
              </div>
            </section>
          ) : (
            <div className="chat-thread" role="log" aria-label="Hội thoại">
              {turns.map((turn, index) => (
                <article
                  className="chat-turn"
                  key={turn.id}
                  ref={index === turns.length - 1 ? latestTurn : null}
                >
                  <p className="chat-bubble">{turn.request}</p>
                  <div className="min-w-0">
                    <div className="mb-2 flex items-center gap-2 text-xs font-medium text-muted-foreground">
                      <span className="chat-turn-mark">
                        <Database size={13} />
                      </span>
                      <span>
                        {modelProviders[turn.model.provider]} ·{" "}
                        {turn.model.model}
                      </span>
                    </div>
                    {!turn.reply && (
                      <p
                        className="flex items-center gap-2 text-sm"
                        role="status"
                      >
                        <LoaderCircle className="size-4 animate-spin" />
                        Đang xử lý yêu cầu…
                      </p>
                    )}
                    {turn.reply?.kind === "error" && (
                      <Alert variant="destructive">
                        <AlertDescription>{turn.reply.text}</AlertDescription>
                      </Alert>
                    )}
                    {turn.reply?.kind === "notice" && (
                      <Alert role="status">
                        <AlertDescription>{turn.reply.text}</AlertDescription>
                      </Alert>
                    )}
                    {turn.reply?.kind === "chat" && (
                      <>
                        <p className="whitespace-pre-wrap wrap-break-word">
                          {turn.reply.answer}
                          {busy === turn.id && <span aria-hidden className="ml-1 inline-block size-2 animate-pulse rounded-full bg-primary" />}
                        </p>
                        {turn.reply.continuationId && busy !== turn.id && (
                          <div className="mt-3 flex flex-wrap items-center gap-3">
                            <span className="text-sm text-muted-foreground">Đã đạt giới hạn token. Câu trả lời chưa hoàn chỉnh.</span>
                            <Button variant="outline" size="sm" disabled={Boolean(busy)}
                              onClick={() => void respond(turn, false)}>Tiếp tục trả lời</Button>
                          </div>
                        )}
                      </>
                    )}
                    {turn.reply?.kind === "knowledge" && (
                      <Card
                        size="sm"
                        role="region"
                        aria-label="Trả lời từ kho quy trình"
                      >
                        <CardContent className="grid gap-3">
                          <p className="whitespace-pre-wrap">
                            {turn.reply.answer}
                          </p>
                          <PolicySources sources={turn.reply.sources} />
                        </CardContent>
                      </Card>
                    )}
                    {turn.error && (
                      <Alert variant="destructive" className="mb-2">
                        <AlertDescription>{turn.error}</AlertDescription>
                      </Alert>
                    )}
                    {turn.reply?.kind === "read" &&
                      (() => {
                        const reply = turn.reply;
                        const result = reply.result;
                        return (
                          <Card
                            size="sm"
                            role="region"
                            aria-label="Kết quả tra cứu"
                          >
                            <CardHeader>
                              <CardTitle>{result.table}</CardTitle>
                              <p className="text-sm text-muted-foreground">
                                {result.filters.join(" · ") ||
                                  "Toàn bộ dữ liệu"}
                              </p>
                            </CardHeader>
                            <CardContent>
                              {result.totalCount != null ? (
                                <p className="text-base">
                                  <strong className="tabular-nums">
                                    {BigInt(result.totalCount).toLocaleString(
                                      "vi-VN",
                                    )}
                                  </strong>{" "}
                                  {result.filters.length
                                    ? "dòng khớp điều kiện"
                                    : "dòng trong bảng"}
                                </p>
                              ) : result.rows.length ? (
                                <DataTable
                                  columns={result.columns}
                                  rows={result.rows}
                                />
                              ) : (
                                <p className="text-muted-foreground">
                                  Không tìm thấy dòng nào khớp điều kiện.
                                </p>
                              )}
                              {(result.page > 1 || result.hasMore) && (
                                <div className="mt-3 flex items-center justify-end gap-2">
                                  <Button
                                    variant="outline"
                                    size="sm"
                                    disabled={result.page <= 1 || Boolean(busy)}
                                    onClick={() =>
                                      paginate(turn, reply, result.page - 1)
                                    }
                                  >
                                    Trang trước
                                  </Button>
                                  <span>Trang {result.page}</span>
                                  <Button
                                    variant="outline"
                                    size="sm"
                                    disabled={!result.hasMore || Boolean(busy)}
                                    onClick={() =>
                                      paginate(turn, reply, result.page + 1)
                                    }
                                  >
                                    Trang sau
                                  </Button>
                                </div>
                              )}
                              <PolicySources sources={reply.sources} />
                            </CardContent>
                          </Card>
                        );
                      })()}
                    {turn.reply?.kind === "preview" &&
                      (() => {
                        const preview = turn.reply.preview;
                        return (
                          <Card
                            size="sm"
                            role="region"
                            aria-label="Xem trước khi xóa"
                          >
                            <CardHeader>
                              <div className="flex flex-wrap items-center justify-between gap-2">
                                <CardTitle>
                                  {preview.code
                                    ? `Phiếu ${preview.code}`
                                    : preview.table}
                                </CardTitle>
                                <Badge variant="outline">Chờ xác nhận</Badge>
                              </div>
                              <p className="text-sm text-muted-foreground">
                                {preview.filter} · Hết hạn{" "}
                                {dates.format(new Date(preview.expiresAt))}
                              </p>
                            </CardHeader>
                            <CardContent>
                              <DataTable
                                columns={lineHeaders(Boolean(preview.code))}
                                rows={preview.rows.map((line) =>
                                  lineCells(line, Boolean(preview.code)),
                                )}
                              />
                              <PolicySources sources={turn.reply.sources} />
                              <div className="mt-3 flex justify-end gap-2">
                                <Button
                                  variant="outline"
                                  size="sm"
                                  disabled={Boolean(busy)}
                                  onClick={() =>
                                    finishPreview(turn, preview, false)
                                  }
                                >
                                  Hủy
                                </Button>
                                <Button
                                  variant="destructive"
                                  size="sm"
                                  disabled={Boolean(busy)}
                                  onClick={() =>
                                    finishPreview(turn, preview, true)
                                  }
                                >
                                  <Trash2 />
                                  Xác nhận xóa {preview.rows.length} dòng
                                </Button>
                              </div>
                            </CardContent>
                          </Card>
                        );
                      })()}
                  </div>
                </article>
              ))}
            </div>
          )}
        </ScrollArea>
      </div>

      <div className="chat-bottom">
        <form className="chat-composer" onSubmit={send}>
          <Textarea
            ref={composer}
            value={value}
            onChange={(event) => setValue(event.target.value)}
            rows={2}
            aria-label="Nội dung yêu cầu"
            placeholder={
              knowledge
                ? "Hỏi về quy trình bệnh viện…"
                : "Nhắn tin, hỏi quy trình hoặc tra cứu dữ liệu…"
            }
            maxLength={1000}
            onKeyDown={(event) => {
              if (
                event.key === "Enter" &&
                !event.shiftKey &&
                !event.nativeEvent.isComposing
              ) {
                event.preventDefault();
                void send();
              }
            }}
          />
          <div className="flex items-center justify-between gap-2">
            <div className="flex min-w-0 items-center gap-1">
              <ModelPicker
                key={setup.revision}
                setup={setup}
                model={model}
                disabled={Boolean(busy)}
                onChange={(next) =>
                  setChosen({ model: next, revision: setup.revision })
                }
              >
                <span className="truncate">{model.model}</span>
                <ChevronDown />
              </ModelPicker>
              <Button
                type="button"
                size="sm"
                variant={knowledge ? "secondary" : "ghost"}
                aria-label="Hỏi kho quy trình"
                aria-pressed={knowledge}
                onClick={() => setKnowledge((previous) => !previous)}
                disabled={Boolean(busy)}
              >
                <BookOpen />
                <span className="hidden sm:inline">Quy trình</span>
              </Button>
            </div>
            <Button
              type="submit"
              size="icon"
              aria-label="Gửi yêu cầu"
              disabled={Boolean(busy) || !value.trim()}
            >
              {busy && turns.some((turn) => turn.id === busy && !turn.reply) ? (
                <LoaderCircle className="animate-spin" />
              ) : (
                <ArrowUp />
              )}
            </Button>
          </div>
        </form>
      </div>
    </main>
  );
}
