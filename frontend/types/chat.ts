import { type ModelChoice } from "@/types/setup";
import { type KnowledgeSource } from "@/types/knowledge";
import { type Preview, type ReadResult } from "@/types/inventory";

export type ActivityEntry = {
  at: string;
  text: string;
  status: "running" | "waiting" | "done" | "error";
};
export type ChatRead = {
  kind: "read";
  id: string;
  result: ReadResult;
  sources?: KnowledgeSource[];
};
export type ChatPreview = {
  kind: "preview";
  preview: Preview;
  sources?: KnowledgeSource[];
};
export type KnowledgeReply = {
  kind: "knowledge";
  answer: string;
  sources: KnowledgeSource[];
};
export type Reply =
  | { kind: "chat"; answer: string; continuationId?: string | null }
  | ChatRead
  | ChatPreview
  | KnowledgeReply
  | { kind: "error" | "notice"; text: string };
export type Turn = {
  id: string;
  request: string;
  model: ModelChoice;
  agentLabel?: string;
  reply?: Reply;
  error?: string;
};
export type ChatRequest = {
  request: string;
  modelId: string;
  continuationId?: string | null;
};
