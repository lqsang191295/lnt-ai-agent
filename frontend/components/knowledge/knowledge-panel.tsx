import { FileText, Upload, BookOpen, LoaderCircle, X, Plus } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { Badge } from "@/components/ui/badge";
import {
  Drawer,
  DrawerClose,
  DrawerContent,
  DrawerDescription,
  DrawerHeader,
  DrawerTitle,
  DrawerTrigger,
} from "@/components/ui/drawer";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { type FileStatus } from "@/types/knowledge";
import { documentUrl } from "@/api/knowledge";
import { useKnowledge } from "@/hooks/use-knowledge";

const statuses: Record<FileStatus, string> = {
  uploaded: "Chưa xử lý",
  queued: "Đang chờ",
  processing: "Đang xử lý",
  ready: "Sẵn sàng",
  failed: "Lỗi",
};
const isProcessing = (status: FileStatus) => status === "queued" || status === "processing";
export function KnowledgePanel() {
  const {
    open,
    toggle,
    library,
    error,
    busy,
    remove,
    setRemove,
    fileInput,
    selectFile,
    upload,
    index,
    confirmRemove,
  } = useKnowledge();
  return (
    <>
      <Drawer direction="right" open={open} onOpenChange={toggle}>
        <DrawerTrigger asChild>
          <Button
            type="button"
            variant="ghost"
            size="sm"
            className="gap-1.5 px-2"
            aria-label="Kho quy trình"
            title="Kho quy trình"
          >
            <BookOpen />
            <span className="hidden md:inline">Kho quy trình</span>
          </Button>
        </DrawerTrigger>
        <DrawerContent className="data-[vaul-drawer-direction=right]:w-[min(100%,38rem)] data-[vaul-drawer-direction=right]:sm:max-w-none">
          <DrawerHeader className="border-b px-5 py-4 pr-14">
            <DrawerTitle>Kho quy trình</DrawerTitle>
            <DrawerDescription>
              Tải quy trình bệnh viện lên và lập chỉ mục để tra cứu trong chat.
            </DrawerDescription>
          </DrawerHeader>
          <DrawerClose asChild>
            <Button
              variant="ghost"
              size="icon"
              className="absolute top-3 right-3"
              aria-label="Đóng kho quy trình"
            >
              <X />
            </Button>
          </DrawerClose>
          <div
            className="min-h-0 flex-1 overflow-y-auto overscroll-contain p-4 sm:p-5"
            data-vaul-no-drag
          >
            <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
              <div className="text-xs text-muted-foreground">
                PDF có văn bản, DOCX, TXT, MD · tối đa 8 MB
              </div>
              <Input
                ref={fileInput}
                type="file"
                aria-label="Chọn tệp quy trình"
                accept=".pdf,.docx,.txt,.md"
                className="hidden"
                onChange={upload}
              />
              <Button size="sm" type="button" disabled={busy} onClick={() => selectFile(null)}>
                <Plus />
                Tải tài liệu lên
              </Button>
            </div>
            {library && (
              <p className="mb-3 text-xs text-muted-foreground">Model tạo vector · {library.model}</p>
            )}
            {error && (
              <Alert className="mb-3" variant="destructive">
                <AlertDescription>{error}</AlertDescription>
              </Alert>
            )}
            {!library && !error && <p role="status">Đang tải kho quy trình…</p>}
            {library?.files.length === 0 && (
              <p className="text-muted-foreground">Chưa có quy trình. Tải tài liệu lên để bắt đầu.</p>
            )}
            <ul className="grid gap-3">
              {library?.files.map((file) => (
                <li key={file.id}>
                  <Card size="sm">
                    <CardContent className="grid min-w-0 gap-2">
                      <div className="flex items-start gap-2.5">
                        <FileText className="mt-0.5 size-4 shrink-0 text-primary" />
                        <div className="min-w-0 flex-1">
                          <a
                            className="block wrap-break-word font-medium underline-offset-2 hover:underline"
                            href={documentUrl(file.versionId)}
                          >
                            {file.fileName}
                          </a>
                          <p className="text-xs text-muted-foreground">
                            Phiên bản {file.revision}
                            {file.activeRevision &&
                              ` · Đang tra cứu v${file.activeRevision} · ${file.chunks} đoạn`}
                          </p>
                        </div>
                        <Badge variant={file.status === "failed" ? "destructive" : "secondary"}>
                          {isProcessing(file.status) && <LoaderCircle className="animate-spin" />}
                          {statuses[file.status]}
                        </Badge>
                      </div>
                      {file.error && <p className="text-sm text-destructive">{file.error}</p>}
                      <div className="flex flex-wrap gap-1.5">
                        <Button
                          type="button"
                          size="sm"
                          variant="outline"
                          disabled={busy || isProcessing(file.status)}
                          onClick={() => index(file.versionId)}
                        >
                          {file.status === "failed"
                            ? "Thử xử lý lại"
                            : file.status === "ready"
                              ? "Kiểm tra chỉ mục"
                              : "Xử lý tài liệu"}
                        </Button>
                        <Button
                          type="button"
                          size="sm"
                          variant="ghost"
                          disabled={busy || isProcessing(file.status)}
                          onClick={() => selectFile(file.id)}
                        >
                          <Upload />
                          Phiên bản mới
                        </Button>
                        <Button
                          type="button"
                          size="sm"
                          variant="ghost"
                          disabled={busy || isProcessing(file.status)}
                          onClick={() => setRemove(file)}
                        >
                          Gỡ
                        </Button>
                      </div>
                    </CardContent>
                  </Card>
                </li>
              ))}
            </ul>
          </div>
        </DrawerContent>
      </Drawer>
      <Dialog
        open={Boolean(remove)}
        onOpenChange={(next) => {
          if (!next) setRemove(undefined);
        }}
      >
        <DialogContent>
          <DialogHeader>
            <DialogTitle>Gỡ tài liệu khỏi kho?</DialogTitle>
            <DialogDescription>
              {remove?.fileName} sẽ được gỡ cùng các phiên bản và vector đã lưu.
            </DialogDescription>
          </DialogHeader>
          <DialogFooter>
            <Button variant="outline" onClick={() => setRemove(undefined)}>
              Giữ tài liệu
            </Button>
            <Button variant="destructive" disabled={busy} onClick={confirmRemove}>
              Gỡ tài liệu
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </>
  );
}
