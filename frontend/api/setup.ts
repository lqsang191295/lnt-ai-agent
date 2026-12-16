import { type Setup, type SetupPayload } from "@/types/setup";
import { api, post } from "@/api/client";

export const getSetup = (signal: AbortSignal) => api<Setup>("/setup", { signal });
export const checkModelConnection = (data: SetupPayload) => post("/setup/model-check", data);
export const checkSqlConnection = (sqlSource: string) => post("/setup/sql-check", { sqlSource });
export const saveSetup = (data: SetupPayload) => post<Setup>("/setup", data);
