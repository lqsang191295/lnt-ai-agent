import { Card, CardContent } from "@/components/ui/card";
import { Activity } from "lucide-react";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { Badge } from "@/components/ui/badge";
import { dates } from "@/lib/format";
import { useActivity } from "@/hooks/use-activity";
import { Panel } from "@/components/shared/panel";

const activityLabel = {
  running: "Bắt đầu",
  waiting: "Chờ xác nhận",
  done: "Hoàn tất",
  error: "Lỗi",
} as const;
export function ActivityPanel() {
  const { activity, activityOpen, setActivityOpen, activityError } = useActivity();
  return (
    <Panel
      title="Hoạt động agent"
      description="Các bước xử lý trong phiên đang chạy."
      icon={<Activity />}
      open={activityOpen}
      onOpenChange={setActivityOpen}
    >
      {activityError && (
        <Alert variant="destructive">
          <AlertDescription>{activityError}</AlertDescription>
        </Alert>
      )}
      {!activityError && !activity.length && (
        <p className="p-2 text-muted-foreground">Chưa có hoạt động.</p>
      )}
      <ol className="grid gap-3">
        {activity.map((entry, index) => (
          <li key={`${entry.at}-${index}`}>
            <Card size="sm">
              <CardContent className="grid gap-1.5">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <Badge variant={entry.status === "error" ? "destructive" : "secondary"}>
                    {activityLabel[entry.status]}
                  </Badge>
                  <time className="text-xs text-muted-foreground" dateTime={entry.at}>
                    {dates.format(new Date(entry.at))}
                  </time>
                </div>
                <p>{entry.text}</p>
              </CardContent>
            </Card>
          </li>
        ))}
      </ol>
    </Panel>
  );
}
