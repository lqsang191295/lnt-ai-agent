"use client";

import { useEffect, useState } from "react";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { api, errorText } from "./api-client";
import { Workspace } from "./workspace";
import { AgentSetup, type Setup } from "./setup";

export default function Home() {
  const [setup, setSetup] = useState<Setup | null>(null);
  const [error, setError] = useState("");
  const [attempt, setAttempt] = useState(0);
  const [editing, setEditing] = useState(false);

  useEffect(() => {
    const controller = new AbortController();
    api<Setup>("/setup", { signal: controller.signal })
      .then((result) => { setSetup(result); setError(""); })
      .catch((error: unknown) => {
        if (!controller.signal.aborted) setError(errorText(error));
      });
    return () => controller.abort();
  }, [attempt]);

  if (!setup) {
    return <main className="grid min-h-dvh place-items-center p-5">
      <Card className="w-full max-w-md">
        <CardHeader><CardTitle>LNT Agent</CardTitle></CardHeader>
        <CardContent className="grid gap-3">
          {error ? <>
            <Alert variant="destructive"><AlertDescription>{error}</AlertDescription></Alert>
            <Button onClick={() => { setError(""); setAttempt(attempt + 1); }}>Thử lại</Button>
          </> : <p role="status">Đang kiểm tra cấu hình…</p>}
        </CardContent>
      </Card>
    </main>;
  }

  return <>
    {setup.ready && <div hidden={editing}><Workspace setup={setup} onEdit={() => setEditing(true)} /></div>}
    {(!setup.ready || editing) && <AgentSetup initial={setup} onSaved={(saved) => {
      setSetup(saved);
      setEditing(false);
    }} onCancel={setup.ready ? () => setEditing(false) : undefined} />}
  </>;
}
