"use client";

import * as React from "react";
import { Clock, LogOut, RefreshCw } from "lucide-react";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { Button } from "@/components/ui/button";

interface IdleTimeoutDialogProps {
  open: boolean;
  secondsRemaining: number;
  onContinue: () => void;
  onLogoutNow: () => void;
}

export function IdleTimeoutDialog({
  open,
  secondsRemaining,
  onContinue,
  onLogoutNow,
}: IdleTimeoutDialogProps) {
  return (
    <Dialog open={open} onOpenChange={(nextOpen) => {
      if (!nextOpen) {
        onContinue();
      }
    }}>
      <DialogContent className="max-w-md border border-border bg-card shadow-xl">
        <DialogHeader className="space-y-3 text-left">
          <div className="inline-flex h-11 w-11 items-center justify-center rounded-xl bg-amber-50 text-amber-700 border border-amber-200">
            <Clock className="h-5 w-5" />
          </div>
          <DialogTitle className="text-lg font-semibold text-foreground">
            Phiên làm việc sắp hết hạn
          </DialogTitle>
          <DialogDescription className="text-sm leading-relaxed text-muted-foreground">
            Bạn chưa thực hiện thao tác nào trong thời gian quy định. Để đảm bảo an toàn tài khoản,
            hệ thống sẽ tự động đăng xuất sau{" "}
            <span className="font-semibold text-amber-700 tabular-nums">
              {secondsRemaining} giây
            </span>
            .
          </DialogDescription>
        </DialogHeader>

        <div className="my-2 rounded-lg border border-border bg-muted/50 px-4 py-3 flex items-center justify-between">
          <span className="text-xs font-medium text-muted-foreground">
            Thời gian còn lại
          </span>
          <span className="text-xl font-bold text-foreground tabular-nums">
            00:{String(Math.max(0, secondsRemaining)).padStart(2, "0")}
          </span>
        </div>

        <DialogFooter className="mt-4 flex flex-col-reverse gap-2 sm:flex-row sm:justify-end sm:space-x-0">
          <Button
            type="button"
            variant="outline"
            onClick={onLogoutNow}
            className="min-h-[44px] gap-2"
          >
            <LogOut className="h-4 w-4" />
            Đăng xuất ngay
          </Button>
          <Button
            type="button"
            onClick={onContinue}
            className="min-h-[44px] gap-2"
          >
            <RefreshCw className="h-4 w-4" />
            Tiếp tục làm việc
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
