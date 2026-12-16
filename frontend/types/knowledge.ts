export type FileStatus = "uploaded" | "queued" | "processing" | "ready" | "failed";
export type KnowledgeFile = {
  id: string;
  versionId: string;
  fileName: string;
  revision: number;
  activeRevision: number | null;
  status: FileStatus;
  error: string | null;
  chunks: number;
};
export type Library = { model: string; files: KnowledgeFile[] };
export type KnowledgeSource = {
  fileName: string;
  location: string;
  excerpt: string;
  url: string;
};
