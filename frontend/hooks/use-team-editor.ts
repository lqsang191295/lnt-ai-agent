import { useState, useEffect } from "react";
import { toast } from "sonner";
import { listModels } from "@/api/chat";
import { getLibrary } from "@/api/knowledge";
import type { SetupForm } from "@/hooks/use-setup-form";
import type { AgentProfile, ModelChoice } from "@/types/setup";
import type { KnowledgeFile } from "@/types/knowledge";

export function useTeamEditor({ draft, updateTeam }: SetupForm) {
  const { team, ready } = draft;
  const [selected, select] = useState("router");
  const [permissions, setPermissions] = useState(false);
  const [files, setFiles] = useState<KnowledgeFile[]>([]);
  const [catalog, setCatalog] = useState<ModelChoice[]>([]);
  useEffect(() => {
    if (!ready) return;
    const c = new AbortController();
    listModels(c.signal)
      .then(setCatalog)
      .catch(() => {
        if (!c.signal.aborted) toast.warning("Chỉ hiển thị model đã lưu.");
      });
    getLibrary(c.signal)
      .then((l) => setFiles(l.files))
      .catch(() => {
        if (!c.signal.aborted) toast.error("Không tải được kho quy trình.");
      });
    return () => c.abort();
  }, [ready]);
  const agent = team?.agents.find((a) => "agent:" + a.id === selected);
  const modelId = agent ? agent.modelId : team?.routerModelId;
  const models = Array.from(
    new Set(
      [...draft.models, ...catalog]
        .map((m) => m.id)
        .concat([draft.provider + "|" + draft.model.trim(), ...(modelId ? [modelId] : [])]),
    ),
  );
  function choose(value: string) {
    select(value);
    setPermissions(false);
  }
  function update(patch: Partial<AgentProfile>) {
    updateTeam({ ...team, agents: team.agents.map((a) => (a === agent ? { ...a, ...patch } : a)) });
  }
  function add() {
    const id = "a" + crypto.randomUUID().slice(0, 12);
    updateTeam({
      ...team,
      agents: [
        ...team.agents,
        {
          id,
          name: "Agent mới",
          description: "",
          prompt: "",
          modelId: null,
          enabled: true,
          tools: [],
          rag: "none",
          documentIds: [],
        },
      ],
    });
    choose("agent:" + id);
  }
  function remove() {
    if (!agent || !window.confirm("Gỡ " + agent.name + " khỏi bản cấu hình đang sửa?")) return;
    updateTeam({ ...team, agents: team.agents.filter((a) => a !== agent) });
    choose("router");
  }
  return {
    team,
    selected,
    choose,
    permissions,
    setPermissions,
    files,
    agent,
    models,
    modelId,
    update,
    add,
    remove,
  };
}
