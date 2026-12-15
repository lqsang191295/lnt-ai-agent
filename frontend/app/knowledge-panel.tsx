"use client";

import { useEffect, useRef, useState, type ChangeEvent } from "react";
import { BookOpen, FileText, LoaderCircle, Plus, Upload, X } from "lucide-react";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { toast } from "sonner";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Drawer, DrawerClose, DrawerContent, DrawerDescription, DrawerHeader, DrawerTitle, DrawerTrigger } from "@/components/ui/drawer";
import { Input } from "@/components/ui/input";
import { api, errorText } from "./api-client";

type FileStatus = "uploaded" | "queued" | "processing" | "ready" | "failed";
type KnowledgeFile = {
  id: string; versionId: string; fileName: string; revision: number; activeRevision: number | null;
  status: FileStatus; error: string | null; chunks: number;
};
type Library = { model: string; files: KnowledgeFile[] };

const statuses: Record<FileStatus, string> = {
  uploaded: "Chưa xử lý", queued: "Đang chờ", processing: "Đang xử lý", ready: "Sẵn sàng", failed: "Lỗi",
};
const isProcessing = (status: FileStatus) => status === "queued" || status === "processing";
const actionHeaders = { "X-Lnt-Action": "inventory" };

async function mutate(path: string, body?: FormData) {
  const response = await fetch(`/api/knowledge${path}`, { method: "POST", headers: actionHeaders, body });
  if (!response.ok) {
    const detail = await response.json().catch(() => null);
    throw new Error(detail?.detail ?? "Không thực hiện được thao tác tài liệu.");
  }
}

export function KnowledgePanel() {
  const [open, setOpen] = useState(false);
  const [library, setLibrary] = useState<Library>();
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);
  const [remove, setRemove] = useState<KnowledgeFile>();
  const fileInput = useRef<HTMLInputElement>(null);
  const replacement = useRef<string | null>(null);

  useEffect(() => {
    if (!open) return;
    const controller = new AbortController();
    let pending = false;
    async function refresh() {
      if (pending) return;
      pending = true;
      try { setLibrary(await api<Library>("/knowledge", { signal: controller.signal })); }
      catch (error) { if (!controller.signal.aborted) setError(errorText(error)); }
      finally { pending = false; }
    }
    void refresh();
    const timer = setInterval(refresh, 2000);
    return () => { controller.abort(); clearInterval(timer); };
  }, [open]);

  function selectFile(documentId: string | null) {
    replacement.current = documentId;
    fileInput.current?.click();
  }

  async function update(action: () => Promise<void>, message: string) {
    setBusy(true);
    setError("");
    try {
      await action();
      toast.success(message);
      setLibrary(await api<Library>("/knowledge"));
    } catch (error) { toast.error(errorText(error)); }
    finally { setBusy(false); }
  }

  function upload(event: ChangeEvent<HTMLInputElement>) {
    const file = event.target.files?.[0];
    event.target.value = "";
    if (!file) return;
    if (file.size > 8 * 1024 * 1024) {
      toast.error("Tệp vượt quá 8 MB. Hãy tách tài liệu rồi tải lại.");
      return;
    }
    const form = new FormData();
    form.set("file", file);
    if (replacement.current) form.set("documentId", replacement.current);
    void update(() => mutate("/upload", form), "Đã tải tài liệu lên.");
  }

  return <>
    <Drawer direction="right" open={open} onOpenChange={(next) => {
      if (next) setError("");
      setOpen(next);
    }}>
      <DrawerTrigger asChild>
        <Button type="button" variant="ghost" size="sm" className="gap-1.5 px-2"
          aria-label="Kho quy trình" title="Kho quy trình"><BookOpen /><span className="hidden md:inline">Kho quy trình</span></Button>
      </DrawerTrigger>
      <DrawerContent className="data-[vaul-drawer-direction=right]:w-[min(100%,38rem)] data-[vaul-drawer-direction=right]:sm:max-w-none">
        <DrawerHeader className="border-b px-5 py-4 pr-14">
          <DrawerTitle>Kho quy trình</DrawerTitle>
          <DrawerDescription>Tải quy trình bệnh viện lên và lập chỉ mục để tra cứu trong chat.</DrawerDescription>
        </DrawerHeader>
        <DrawerClose asChild><Button variant="ghost" size="icon" className="absolute top-3 right-3" aria-label="Đóng kho quy trình"><X /></Button></DrawerClose>
        <div className="min-h-0 flex-1 overflow-y-auto overscroll-contain p-4 sm:p-5" data-vaul-no-drag>
          <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
            <div className="text-xs text-muted-foreground">PDF có văn bản, DOCX, TXT, MD · tối đa 8 MB</div>
            <Input ref={fileInput} type="file" aria-label="Chọn tệp quy trình" accept=".pdf,.docx,.txt,.md" className="hidden" onChange={upload} />
            <Button size="sm" type="button" disabled={busy} onClick={() => selectFile(null)}><Plus />Tải tài liệu lên</Button>
          </div>
          {library && <p className="mb-3 text-xs text-muted-foreground">Model tạo vector · {library.model}</p>}
          {error && <Alert className="mb-3" variant="destructive"><AlertDescription>{error}</AlertDescription></Alert>}
          {!library && !error && <p role="status">Đang tải kho quy trình…</p>}
          {library?.files.length === 0 && <p className="text-muted-foreground">Chưa có quy trình. Tải tài liệu lên để bắt đầu.</p>}
          <ul className="grid gap-3">
            {library?.files.map((file) => <li key={file.id}>
              <Card size="sm">
                <CardContent className="grid min-w-0 gap-2">
                  <div className="flex items-start gap-2.5">
                    <FileText className="mt-0.5 size-4 shrink-0 text-primary" />
                    <div className="min-w-0 flex-1">
                      <a className="block wrap-break-word font-medium underline-offset-2 hover:underline"
                        href={`/api/knowledge/files/${file.versionId}`}>{file.fileName}</a>
                      <p className="text-xs text-muted-foreground">
                        Phiên bản {file.revision}
                        {file.activeRevision && ` · Đang tra cứu v${file.activeRevision} · ${file.chunks} đoạn`}
                      </p>
                    </div>
                    <Badge variant={file.status === "failed" ? "destructive" : "secondary"}>
                      {isProcessing(file.status) && <LoaderCircle className="animate-spin" />}{statuses[file.status]}
                    </Badge>
                  </div>
                  {file.error && <p className="text-sm text-destructive">{file.error}</p>}
                  <div className="flex flex-wrap gap-1.5">
                    <Button type="button" size="sm" variant="outline" disabled={busy || isProcessing(file.status)}
                      onClick={() => update(() => mutate(`/versions/${file.versionId}/index`), "Đã gửi yêu cầu xử lý tài liệu.")}>
                      {file.status === "failed" ? "Thử xử lý lại" : file.status === "ready" ? "Kiểm tra chỉ mục" : "Xử lý tài liệu"}
                    </Button>
                    <Button type="button" size="sm" variant="ghost" disabled={busy || isProcessing(file.status)}
                      onClick={() => selectFile(file.id)}><Upload />Phiên bản mới</Button>
                    <Button type="button" size="sm" variant="ghost" disabled={busy || isProcessing(file.status)}
                      onClick={() => setRemove(file)}>Gỡ</Button>
                  </div>
                </CardContent>
              </Card>
            </li>)}
          </ul>
        </div>
      </DrawerContent>
    </Drawer>
    <Dialog open={Boolean(remove)} onOpenChange={(next) => { if (!next) setRemove(undefined); }}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Gỡ tài liệu khỏi kho?</DialogTitle>
          <DialogDescription>{remove?.fileName} sẽ được gỡ cùng các phiên bản và vector đã lưu.</DialogDescription>
        </DialogHeader>
        <DialogFooter>
          <Button variant="outline" onClick={() => setRemove(undefined)}>Giữ tài liệu</Button>
          <Button variant="destructive" disabled={busy} onClick={() => {
            if (!remove) return;
            const id = remove.id;
            setRemove(undefined);
            void update(() => mutate(`/${id}/remove`), "Đã gỡ tài liệu.");
          }}>Gỡ tài liệu</Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  </>;
}
