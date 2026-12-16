import { useState, useEffect } from "react";
import { type ActivityEntry } from "@/types/chat";
import { errorText } from "@/api/client";
import { getActivity } from "@/api/chat";

export function useActivity() {
  const [activityOpen, setActivityOpen] = useState(false);
  const [activity, setActivity] = useState<ActivityEntry[]>([]);
  const [activityError, setActivityError] = useState("");
  useEffect(() => {
    if (!activityOpen) return;
    const controller = new AbortController();
    let pending = false;
    async function poll() {
      if (pending) return;
      pending = true;
      try {
        setActivity(await getActivity(controller.signal));
        setActivityError("");
      } catch (error) {
        if (!controller.signal.aborted) setActivityError(errorText(error));
      } finally {
        pending = false;
      }
    }
    void poll();
    const timer = setInterval(poll, 1500);
    return () => {
      controller.abort();
      clearInterval(timer);
    };
  }, [activityOpen]);
  return { activity, activityOpen, setActivityOpen, activityError };
}
