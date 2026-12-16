import { useState } from "react";
import { Database, Settings2 } from "lucide-react";
import { Button } from "@/components/ui/button";
import { ScrollArea } from "@/components/ui/scroll-area";
import { type Setup } from "@/types/setup";
import { useHistory } from "@/hooks/use-history";
import { useChat } from "@/hooks/use-chat";
import { KnowledgePanel } from "@/components/knowledge/knowledge-panel";
import { ActivityPanel } from "@/components/activity/activity-panel";
import { HistoryPanel } from "@/components/history/history-panel";
import { ChatComposer } from "@/components/chat/chat-composer";
import { ChatTurn } from "@/components/chat/chat-turn";
import { Welcome } from "@/components/chat/welcome";

export function Workspace({ setup, onEdit }: { setup: Setup; onEdit: () => void }) {
  const [busy, setBusy] = useState<string | null>(null);
  const history = useHistory(setBusy);
  const chat = useChat(setup, busy, setBusy, async () => {
    if (history.historyOpen) await history.loadHistory(1);
  });
  const { viewport, turns, latestTurn } = chat;
  return (
    <main id="request" className="chat-shell">
      <header className="chat-top">
        <div className="flex min-w-0 items-center gap-2.5">
          <span className="chat-mark">
            <Database size={17} />
          </span>
          <div className="min-w-0">
            <div className="truncate text-sm font-semibold sm:text-base">LNT Agent</div>
            <div className="hidden text-xs text-muted-foreground sm:block">SQL Server test</div>
          </div>
          <KnowledgePanel />
        </div>
        <div className="flex items-center gap-1">
          <ActivityPanel />
          <HistoryPanel state={history} busy={busy} />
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
            <Welcome chat={chat} />
          ) : (
            <div className="chat-thread" role="log" aria-label="Hội thoại">
              {turns.map((turn, index) => (
                <article
                  className="chat-turn"
                  key={turn.id}
                  ref={index === turns.length - 1 ? latestTurn : null}
                >
                  <ChatTurn turn={turn} chat={chat} />
                </article>
              ))}
            </div>
          )}
        </ScrollArea>
      </div>
      <ChatComposer chat={chat} setup={setup} />
    </main>
  );
}
