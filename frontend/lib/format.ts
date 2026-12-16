import { type ReactNode } from "react";
import { type Line } from "@/types/inventory";

export const dates = new Intl.DateTimeFormat("vi-VN", {
  dateStyle: "short",
  timeStyle: "short",
  timeZone: "Asia/Bangkok",
});
export function receiptDate(value: string | null) {
  if (!value) return "";
  return value.replace("T", " ");
}

export function targetName(entry: { code: string | null; table: string }) {
  return entry.code ? `phiếu ${entry.code}` : `bảng ${entry.table}`;
}
export function lineCells(line: Line, inventory: boolean): ReactNode[] {
  return inventory
    ? [line.id, line.itemName, line.quantity, line.unit]
    : [line.id, line.soPhieu, line.gioiTinh, receiptDate(line.ngay)];
}

export const lineHeaders = (inventory: boolean) =>
  inventory ? ["ID", "Vật tư", "Số lượng", "Đơn vị"] : ["ID", "Số phiếu", "Giới tính", "Ngày"];
