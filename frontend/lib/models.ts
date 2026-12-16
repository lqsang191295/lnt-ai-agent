export const modelProviders = {
  local: "Local",
  openai: "OpenAI",
  gemini: "Gemini",
  anthropic: "Claude",
};
export const providers = [
  { id: "local", name: "Local", detail: "llama.cpp, Ollama", model: "lnt-qwen" },
  { id: "openai", name: "OpenAI", detail: "API GPT", model: "gpt-4.1-mini" },
  { id: "gemini", name: "Google Gemini", detail: "Gemini API", model: "gemini-2.5-flash" },
  { id: "anthropic", name: "Anthropic", detail: "API Claude", model: "claude-haiku-4-5" },
] as const;
