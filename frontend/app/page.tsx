"use client";

import { useState } from "react";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { useAgentSetup } from "@/hooks/use-agent-setup";
import { Workspace } from "@/components/chat/workspace";
import { AgentSetup } from "@/components/setup/agent-setup";

export default function Home() {
  const { setup, setSetup, error, retry } = useAgentSetup();
  const [editing, setEditing] = useState(false);
  if (!setup) {
    return (
      <main className="grid min-h-dvh place-items-center p-5">
        <Card className="w-full max-w-md">
          <CardHeader>
            <CardTitle>LNT Agent</CardTitle>
          </CardHeader>
          <CardContent className="grid gap-3">
            {error ? (
              <>
                <Alert variant="destructive">
                  <AlertDescription>{error}</AlertDescription>
                </Alert>
                <Button onClick={retry}>Thử lại</Button>
              </>
            ) : (
              <p role="status">Đang kiểm tra cấu hình…</p>
            )}
          </CardContent>
        </Card>
      </main>
    );
  }

  return (
    <>
      {setup.ready && (
        <div hidden={editing}>
          <Workspace setup={setup} onEdit={() => setEditing(true)} />
        </div>
      )}
      {(!setup.ready || editing) && (
        <AgentSetup
          initial={setup}
          onSaved={(saved) => {
            setSetup(saved);
            setEditing(false);
          }}
          onCancel={setup.ready ? () => setEditing(false) : undefined}
        />
      )}
    </>
  );
}
