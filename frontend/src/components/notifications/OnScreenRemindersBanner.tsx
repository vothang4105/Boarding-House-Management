"use client";

import * as React from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { AlertTriangle, ArrowRight, BellRing, Wrench } from "lucide-react";
import { Button } from "@/components/ui/button";
import { notificationsApi } from "@/lib/api-client";
import type { NotificationItem, TicketSummary } from "@/types/api";

interface StaffRemindersProps {
  mode: "staff";
  tickets: TicketSummary[];
}

interface TenantRemindersProps {
  mode: "tenant";
  notifications: NotificationItem[];
  onMarkedRead?: (notificationId: string) => void;
}

type OnScreenRemindersBannerProps = StaffRemindersProps | TenantRemindersProps;

export function OnScreenRemindersBanner(props: OnScreenRemindersBannerProps) {
  const router = useRouter();

  if (props.mode === "staff") {
    const newOrUrgentTickets = props.tickets.filter(
      (t) => t.status === "NEW" || (t.severity === "URGENT" && t.status === "IN_PROGRESS")
    );
    if (newOrUrgentTickets.length === 0) return null;

    const urgentCount = newOrUrgentTickets.filter((t) => t.severity === "URGENT").length;
    const latest = newOrUrgentTickets[0];
    const isUrgent = urgentCount > 0;

    return (
      <section
        aria-label="Nhắc nhở sự cố cần xử lý"
        className={`rounded-xl border px-4 py-3.5 flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3 ${
          isUrgent
            ? "border-rose-300 bg-rose-50/80 dark:border-rose-900 dark:bg-rose-950/25"
            : "border-amber-300 bg-amber-50/80 dark:border-amber-900 dark:bg-amber-950/25"
        }`}
      >
        <div className="flex items-start gap-2.5 min-w-0">
          {isUrgent ? (
            <AlertTriangle className="h-5 w-5 text-rose-600 shrink-0 mt-0.5" />
          ) : (
            <Wrench className="h-5 w-5 text-amber-600 shrink-0 mt-0.5" />
          )}
          <div className="min-w-0 space-y-0.5 text-sm">
            <div className="font-bold text-foreground tabular-nums">
              {isUrgent
                ? `Có ${urgentCount} sự cố khẩn cấp và ${newOrUrgentTickets.length} phiếu cần xử lý ngay`
                : `Có ${newOrUrgentTickets.length} phiếu sự cố mới chờ tiếp nhận`}
            </div>
            <div className="text-xs text-muted-foreground truncate">
              Mới nhất: {latest.ticketCode} · Phòng {latest.roomNumber} · {latest.title}
            </div>
          </div>
        </div>

        <Link href="/tickets" className="shrink-0 w-full sm:w-auto">
          <Button
            size="sm"
            variant={isUrgent ? "destructive" : "default"}
            className="w-full sm:w-auto min-h-[42px] gap-1.5"
          >
            <Wrench className="h-4 w-4" />
            Xử lý sự cố
            <ArrowRight className="h-4 w-4" />
          </Button>
        </Link>
      </section>
    );
  }

  const unreadTicketNotifications = props.notifications.filter((n) => !n.isRead);
  if (unreadTicketNotifications.length === 0) return null;

  const latestNotification = unreadTicketNotifications[0];

  const handleOpenTenantTickets = async () => {
    try {
      await notificationsApi.markAsRead(latestNotification.id);
      props.onMarkedRead?.(latestNotification.id);
    } catch {
      // Vẫn chuyển trang ngay cả khi gọi đánh dấu tạm lỗi
    }
    router.push("/my-tickets");
  };

  return (
    <section
      aria-label="Nhắc nhở phản hồi sự cố mới"
      className="rounded-xl border border-teal-300 bg-teal-50/80 dark:border-teal-900 dark:bg-teal-950/25 px-4 py-3.5 flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3"
    >
      <div className="flex items-start gap-2.5 min-w-0">
        <BellRing className="h-5 w-5 text-primary shrink-0 mt-0.5" />
        <div className="min-w-0 space-y-0.5 text-sm">
          <div className="font-bold text-foreground tabular-nums">
            {unreadTicketNotifications.length === 1
              ? latestNotification.title
              : `Bạn có ${unreadTicketNotifications.length} cập nhật mới về sự cố đã báo`}
          </div>
          <div className="text-xs text-muted-foreground line-clamp-1">
            {latestNotification.content}
          </div>
        </div>
      </div>

      <Button
        type="button"
        size="sm"
        onClick={() => void handleOpenTenantTickets()}
        className="w-full sm:w-auto min-h-[42px] gap-1.5 shrink-0"
      >
        <Wrench className="h-4 w-4" />
        Xem sự cố
        <ArrowRight className="h-4 w-4" />
      </Button>
    </section>
  );
}
