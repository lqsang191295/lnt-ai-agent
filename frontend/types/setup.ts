export type AgentProfile = {
  id: string;
  name: string;
  description: string;
  prompt: string;
  modelId: string | null;
  enabled: boolean;
  tools: string[];
  rag: "none" | "all" | "selected";
  documentIds: string[];
};
export type AgentTeam = {
  routerPrompt: string;
  routerModelId: string | null;
  agents: AgentProfile[];
  allowCloud: boolean;
};
export type Provider = "local" | "openai" | "gemini" | "anthropic";
export type Knowledge = { name: string; text: string };

export type Setup = {
  team: AgentTeam;
  ready: boolean;
  provider: Provider;
  model: string;
  maxTokens: number;
  localUrl: string;
  cloudConsent: boolean;
  prompt: string;
  documents: Knowledge[];
  revision: string | null;
  hasApiKey: boolean;
  models: ModelChoice[];
  sqlSource: string;
  sqlSources: { id: string; server: string; database: string }[];
};
export type ModelChoice = { id: string; provider: Provider; model: string };
export type SetupPayload = Setup & { apiKey: string; reviewConfirmed: boolean };
