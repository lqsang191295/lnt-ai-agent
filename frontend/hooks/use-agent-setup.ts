import { useState, useEffect } from "react";
import { type Setup } from "@/types/setup";
import { errorText } from "@/api/client";
import { getSetup } from "@/api/setup";

export function useAgentSetup() {
  const [setup, setSetup] = useState<Setup | null>(null);
  const [error, setError] = useState("");
  const [attempt, setAttempt] = useState(0);
  useEffect(() => {
    const controller = new AbortController();
    getSetup(controller.signal)
      .then((result) => {
        setSetup(result);
        setError("");
      })
      .catch((error: unknown) => {
        if (!controller.signal.aborted) setError(errorText(error));
      });
    return () => controller.abort();
  }, [attempt]);
  return {
    setup,
    setSetup,
    error,
    retry: () => {
      setError("");
      setAttempt((n) => n + 1);
    },
  };
}
