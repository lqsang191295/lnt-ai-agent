import { Button } from "@/components/ui/button";
import { type ReactNode } from "react";
import { X } from "lucide-react";
import {
  Drawer,
  DrawerClose,
  DrawerContent,
  DrawerDescription,
  DrawerHeader,
  DrawerTitle,
  DrawerTrigger,
} from "@/components/ui/drawer";

export function Panel({
  title,
  description,
  icon,
  open,
  onOpenChange,
  children,
}: {
  title: string;
  description: string;
  icon: ReactNode;
  open: boolean;
  onOpenChange: (open: boolean) => void;
  children: ReactNode;
}) {
  return (
    <Drawer direction="right" open={open} onOpenChange={onOpenChange}>
      <DrawerTrigger asChild>
        <Button variant="ghost" className="gap-2 px-2.5 sm:px-3" aria-label={title} title={title}>
          {icon}
          <span className="hidden sm:inline">{title}</span>
        </Button>
      </DrawerTrigger>
      <DrawerContent className="data-[vaul-drawer-direction=right]:w-[min(100%,44rem)] data-[vaul-drawer-direction=right]:sm:max-w-none">
        <DrawerHeader className="border-b px-5 py-4 pr-14">
          <DrawerTitle>{title}</DrawerTitle>
          <DrawerDescription>{description}</DrawerDescription>
        </DrawerHeader>
        <DrawerClose asChild>
          <Button
            className="absolute top-3 right-3"
            size="icon"
            variant="ghost"
            aria-label={`Đóng ${title}`}
          >
            <X />
          </Button>
        </DrawerClose>
        <div className="min-h-0 flex-1 overflow-y-auto overscroll-contain p-4 sm:p-5" data-vaul-no-drag>
          {children}
        </div>
      </DrawerContent>
    </Drawer>
  );
}
