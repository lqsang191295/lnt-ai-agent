import { Database, LoaderCircle } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { type Turn } from "@/types/chat";
import { modelProviders } from "@/lib/models";
import { type ChatState } from "@/hooks/use-chat";
import { PolicySources } from "@/components/knowledge/policy-sources";
import { ReadCard } from "@/components/chat/read-card";
import { PreviewCard } from "@/components/chat/preview-card";

export function ChatTurn({ turn, chat }: { turn: Turn; chat: ChatState }) {
  const { busy, respond, paginate, finishPreview } = chat;
  const reply = turn.reply;
  return (
    <>
      <p className="chat-bubble">{turn.request}</p>
      <div className="min-w-0">
        <div className="mb-2 flex items-center gap-2 text-xs font-medium text-muted-foreground">
          <span className="chat-turn-mark">
            <Database size={13} />
          </span>
          <span>
            {turn.agentLabel ?? `${modelProviders[turn.model.provider]} · ${turn.model.model}`}
          </span>
        </div>
        {!turn.reply && (
          <p className="flex items-center gap-2 text-sm" role="status">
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
              {busy === turn.id && (
                <span
                  aria-hidden
                  className="ml-1 inline-block size-2 animate-pulse rounded-full bg-primary"
                />
              )}
            </p>
            {turn.reply.continuationId && busy !== turn.id && (
              <div className="mt-3 flex flex-wrap items-center gap-3">
                <span className="text-sm text-muted-foreground">
                  Đã đạt giới hạn token. Câu trả lời chưa hoàn chỉnh.
                </span>
                <Button
                  variant="outline"
                  size="sm"
                  disabled={Boolean(busy)}
                  onClick={() => void respond(turn)}
                >
                  Tiếp tục trả lời
                </Button>
              </div>
            )}
          </>
        )}
        {turn.reply?.kind === "knowledge" && (
          <Card size="sm" role="region" aria-label="Trả lời từ kho quy trình">
            <CardContent className="grid gap-3">
              <p className="whitespace-pre-wrap">{turn.reply.answer}</p>
              <PolicySources sources={turn.reply.sources} />
            </CardContent>
          </Card>
        )}
        {turn.error && (
          <Alert variant="destructive" className="mb-2">
            <AlertDescription>{turn.error}</AlertDescription>
          </Alert>
        )}
        {reply?.kind === "read" && (
          <ReadCard
            reply={reply}
            busy={Boolean(busy)}
            onPage={(page) => void paginate(turn, reply, page)}
          />
        )}
        {reply?.kind === "preview" && (
          <PreviewCard
            reply={reply}
            busy={Boolean(busy)}
            onDecision={(confirm) => void finishPreview(turn, reply.preview, confirm)}
          />
        )}
      </div>
    </>
  );
}
