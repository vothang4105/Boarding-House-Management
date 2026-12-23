"use client";

import * as React from "react";
import { useRouter } from "next/navigation";
import {
  Bell,
  CheckCheck,
  FileText,
  Loader2,
  Receipt,
  Wrench,
} from "lucide-react";
import { toast } from "sonner";
import { notificationsApi } from "@/lib/api-client";
import { formatDateTimeVN } from "@/lib/formatters";
import type { NotificationItem, NotificationTypeCode } from "@/types/api";

const POLL_INTERVAL_MS = 30_000;

function getNotificationIcon(type: NotificationTypeCode) {
  switch (type) {
    case "INVOICE":
      return Receipt;
    case "TICKET":
      return Wrench;
    case "CONTRACT":
      return FileText;
    default:
      return Bell;
  }
}

export function NotificationBell() {
  const router = useRouter();
  const containerRef = React.useRef<HTMLDivElement | null>(null);

  const [open, setOpen] = React.useState(false);
  const [unreadOnly, setUnreadOnly] = React.useState(false);
  const [unreadCount, setUnreadCount] = React.useState(0);
  const [items, setItems] = React.useState<NotificationItem[]>([]);
  const [loading, setLoading] = React.useState(false);
  const [markingAll, setMarkingAll] = React.useState(false);

  const loadNotifications = React.useCallback(
    async (silent = false) => {
      if (!silent) setLoading(true);
      try {
        const res = await notificationsApi.list({
          unreadOnly,
          page: 1,
          pageSize: 15,
        });
        if (res.success && res.data) {
          setUnreadCount(res.data.unreadCount);
          setItems(res.data.page.items);
        }
      } catch {
        // Không làm phiền khi polling nền gặp lỗi mạng tạm thời
      } finally {
        if (!silent) setLoading(false);
      }
    },
    [unreadOnly]
  );

  // Nạp lần đầu & làm mới định kỳ mỗi 30 giây + khi quay lại tab
  React.useEffect(() => {
    void loadNotifications(true);

    const intervalId = window.setInterval(() => {
      if (document.visibilityState === "visible") {
        void loadNotifications(true);
      }
    }, POLL_INTERVAL_MS);

    const handleFocus = () => {
      void loadNotifications(true);
    };

    window.addEventListener("focus", handleFocus);
    return () => {
      window.clearInterval(intervalId);
      window.removeEventListener("focus", handleFocus);
    };
  }, [loadNotifications]);

  // Nạp lại ngay khi mở hộp thông báo hoặc đổi tab lọc
  React.useEffect(() => {
    if (open) {
      void loadNotifications(false);
    }
  }, [open, loadNotifications]);

  // Đóng popover khi bấm ra ngoài hoặc nhấn Escape
  React.useEffect(() => {
    if (!open) return;

    const handlePointerDown = (event: MouseEvent) => {
      if (containerRef.current && !containerRef.current.contains(event.target as Node)) {
        setOpen(false);
      }
    };

    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.key === "Escape") {
        setOpen(false);
      }
    };

    document.addEventListener("mousedown", handlePointerDown);
    window.addEventListener("keydown", handleKeyDown);
    return () => {
      document.removeEventListener("mousedown", handlePointerDown);
      window.removeEventListener("keydown", handleKeyDown);
    };
  }, [open]);

  const handleNotificationClick = async (item: NotificationItem) => {
    if (!item.isRead) {
      try {
        const res = await notificationsApi.markAsRead(item.id);
        if (res.success && res.data) {
          setUnreadCount(res.data.unreadCount);
          setItems((prev) =>
            unreadOnly
              ? prev.filter((n) => n.id !== item.id)
              : prev.map((n) => (n.id === item.id ? { ...n, isRead: true } : n))
          );
        }
      } catch {
        // Vẫn cho phép điều hướng dù gọi đánh dấu tạm lỗi
      }
    }

    setOpen(false);
    if (item.targetUrl) {
      router.push(item.targetUrl);
    }
  };

  const handleMarkAllRead = async () => {
    if (unreadCount === 0 || markingAll) return;
    setMarkingAll(true);
    try {
      const res = await notificationsApi.markAllAsRead();
      if (res.success && res.data) {
        setUnreadCount(res.data.unreadCount);
        setItems((prev) => (unreadOnly ? [] : prev.map((n) => ({ ...n, isRead: true }))));
        toast.success("Đã đánh dấu tất cả thông báo là đã đọc.");
      }
    } catch {
      toast.error("Không thể cập nhật trạng thái thông báo.");
    } finally {
      setMarkingAll(false);
    }
  };

  const badgeLabel = unreadCount > 99 ? "99+" : String(unreadCount);

  return (
    <div ref={containerRef} className="relative">
      <button
        type="button"
        aria-label="Hộp thông báo"
        aria-expanded={open}
        aria-haspopup="dialog"
        onClick={() => setOpen((prev) => !prev)}
        className="relative flex h-11 w-11 items-center justify-center rounded-lg text-muted-foreground transition-colors hover:bg-muted hover:text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
      >
        <Bell className="h-5 w-5" />
        {unreadCount > 0 && (
          <span className="absolute -top-0.5 -right-0.5 flex min-w-[20px] h-5 items-center justify-center rounded-full bg-rose-600 px-1 text-[10px] font-bold text-white tabular-nums leading-none shadow-sm">
            {badgeLabel}
          </span>
        )}
      </button>

      {open && (
        <div
          role="dialog"
          aria-label="Danh sách thông báo"
          className="fixed left-4 right-4 top-16 z-50 sm:absolute sm:left-auto sm:right-0 sm:top-full sm:mt-2 sm:w-96 rounded-xl border border-border bg-card text-card-foreground shadow-lg overflow-hidden"
        >
          {/* Popover Header */}
          <div className="flex items-center justify-between gap-2 border-b border-border px-4 py-3">
            <div className="flex items-center gap-2">
              <span className="text-sm font-semibold text-foreground">Thông báo</span>
              {unreadCount > 0 && (
                <span className="rounded-full bg-primary/10 px-2 py-0.5 text-[11px] font-semibold text-primary tabular-nums">
                  {unreadCount} mới
                </span>
              )}
            </div>
            <button
              type="button"
              onClick={() => void handleMarkAllRead()}
              disabled={unreadCount === 0 || markingAll}
              className="inline-flex min-h-[34px] items-center gap-1 rounded-md px-2 text-xs font-medium text-primary hover:bg-primary/10 disabled:opacity-40 disabled:pointer-events-none transition-colors"
            >
              {markingAll ? (
                <Loader2 className="h-3.5 w-3.5 animate-spin" />
              ) : (
                <CheckCheck className="h-3.5 w-3.5" />
              )}
              <span>Đọc tất cả</span>
            </button>
          </div>

          {/* Filter Switch */}
          <div className="flex items-center gap-1.5 border-b border-border bg-muted/30 px-4 py-2">
            <button
              type="button"
              onClick={() => setUnreadOnly(false)}
              className={`min-h-[34px] rounded-md px-3 text-xs font-semibold transition-colors ${
                !unreadOnly
                  ? "bg-primary text-primary-foreground"
                  : "text-muted-foreground hover:bg-muted hover:text-foreground"
              }`}
            >
              Tất cả
            </button>
            <button
              type="button"
              onClick={() => setUnreadOnly(true)}
              className={`min-h-[34px] rounded-md px-3 text-xs font-semibold transition-colors ${
                unreadOnly
                  ? "bg-primary text-primary-foreground"
                  : "text-muted-foreground hover:bg-muted hover:text-foreground"
              }`}
            >
              Chưa đọc
            </button>
          </div>

          {/* List Body */}
          <div className="max-h-[65vh] sm:max-h-96 overflow-y-auto divide-y divide-border">
            {loading ? (
              <div className="py-10 flex items-center justify-center gap-2 text-xs text-muted-foreground">
                <Loader2 className="h-4 w-4 animate-spin text-primary" />
                <span>Đang tải thông báo...</span>
              </div>
            ) : items.length === 0 ? (
              <div className="py-10 px-4 text-center text-xs text-muted-foreground">
                {unreadOnly ? "Không có thông báo chưa đọc." : "Chưa có thông báo nào."}
              </div>
            ) : (
              items.map((item) => {
                const Icon = getNotificationIcon(item.type);
                return (
                  <button
                    key={item.id}
                    type="button"
                    onClick={() => void handleNotificationClick(item)}
                    className={`w-full text-left px-4 py-3 flex items-start gap-3 transition-colors hover:bg-muted/60 ${
                      !item.isRead ? "bg-primary/[0.04]" : ""
                    }`}
                  >
                    <div
                      className={`mt-0.5 flex h-8 w-8 shrink-0 items-center justify-center rounded-lg ${
                        !item.isRead
                          ? "bg-primary/15 text-primary"
                          : "bg-muted text-muted-foreground"
                      }`}
                    >
                      <Icon className="h-4 w-4" />
                    </div>

                    <div className="min-w-0 flex-1 space-y-0.5">
                      <div className="flex items-start justify-between gap-2">
                        <span
                          className={`text-xs leading-snug break-words ${
                            !item.isRead
                              ? "font-semibold text-foreground"
                              : "font-medium text-muted-foreground"
                          }`}
                        >
                          {item.title}
                        </span>
                        {!item.isRead && (
                          <span
                            aria-label="Chưa đọc"
                            className="mt-1 h-2 w-2 shrink-0 rounded-full bg-primary"
                          />
                        )}
                      </div>
                      <p className="text-xs text-muted-foreground line-clamp-2 break-words">
                        {item.content}
                      </p>
                      <div className="text-[11px] text-muted-foreground/80 tabular-nums pt-0.5">
                        {formatDateTimeVN(item.createdAt)}
                      </div>
                    </div>
                  </button>
                );
              })
            )}
          </div>
        </div>
      )}
    </div>
  );
}
